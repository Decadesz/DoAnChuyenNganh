using CodeLab.Web.Data;
using CodeLab.Web.Models;
using Microsoft.EntityFrameworkCore;
using System.Data;
namespace CodeLab.Web.Services;
public class PaymentService(CodeLabContext db, PayOsGateway gateway)
{
    // Chỉ đóng đơn chưa từng tạo giao dịch, kể cả giao dịch đang khởi tạo cũng phải giữ lại.
    private Task<int> ExpireUnused(IQueryable<DonHang> orders, DateTime now)
    {
        return orders.Where(x => x.TrangThai == "ChoThanhToan" && x.HetHanLuc <= now
                && !db.GiaoDichThanhToan.Any(p => p.MaDonHang == x.MaDonHang))
            .ExecuteUpdateAsync(set => set.SetProperty(x => x.TrangThai, "HetHan"));
    }

    public Task<int> ExpireUnusedOrders() => ExpireUnused(db.DonHang, DateTime.UtcNow);

    public async Task<DonHang> Create(string user, int course)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var c = await db.KhoaHoc.SingleOrDefaultAsync(x => x.MaKhoaHoc == course && x.MoBan && x.HienThi) ?? throw new InvalidOperationException("Khóa học chưa mở bán.");
        if (await db.QuyenHoc.AnyAsync(x => x.MaHocVien == user && x.MaKhoaHoc == course))
            throw new InvalidOperationException("Bạn đã có quyền học, không cần mua lại.");
        var now = DateTime.UtcNow;
        // Cập nhật ngay nếu học viên mua lại trước lượt quét tiếp theo.
        await ExpireUnused(db.DonHang.Where(x => x.MaHocVien == user && x.MaKhoaHoc == course), now);
        var pending = await db.DonHang.SingleOrDefaultAsync(x => x.MaHocVien == user && x.MaKhoaHoc == course && x.TrangThai == "ChoThanhToan");
        if (pending != null)
        {
            await tx.CommitAsync();
            return pending;
        }
        var order = new DonHang { MaHocVien = user, MaKhoaHoc = course, TenKhoaHocLucMua = c.TenKhoaHoc, SoTien = c.HocPhi, TrangThai = "ChoThanhToan", NgayTao = now, HetHanLuc = now.AddMinutes(30) };
        db.Add(order);
        await db.SaveChangesAsync();
        if (c.HocPhi == 0)
        {
            order.TrangThai = "DaThanhToan";
            order.NgayThanhToan = now;
            db.QuyenHoc.Add(new()
            {
                MaHocVien = user,
                MaKhoaHoc = course,
                MaDonHang = order.MaDonHang,
                NgayCap = now,
                NguonCap = "TuDong",
                GhiChu = "Đăng ký khóa học miễn phí; không phát sinh giao dịch tiền."
            });
            await db.SaveChangesAsync();
        }
        await tx.CommitAsync();
        return order;
    }
    public async Task<string> Checkout(DonHang order)
    {
        if (order.TrangThai != "ChoThanhToan")
            throw new InvalidOperationException("Đơn hàng không còn chờ thanh toán.");
        gateway.ValidateSettings();
        bool firstAttempt = false;
        GiaoDichThanhToan? payment;
        // Serialize the local reservation. Two clicks must reuse one remote order code.
        await using (var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable))
        {
            // Đọc lại đơn trong transaction trước khi giữ mã giao dịch.
            await db.Entry(order).ReloadAsync();
            if (db.Entry(order).State == EntityState.Detached || order.TrangThai != "ChoThanhToan")
                throw new InvalidOperationException("Đơn hàng không còn chờ thanh toán.");
            if (order.HetHanLuc <= DateTime.UtcNow)
                throw new InvalidOperationException("Đã quá hạn. Nếu có giao dịch, hãy kiểm tra thanh toán trước khi mua lại.");
            payment = await db.GiaoDichThanhToan.SingleOrDefaultAsync(x => x.MaDonHang == order.MaDonHang);
            if (payment == null)
            {
                firstAttempt = true;
                payment = new()
                {
                    MaDonHang = order.MaDonHang,
                    MaLenhThanhToan = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() * 1000 + System.Security.Cryptography.RandomNumberGenerator.GetInt32(1000),
                    SoTien = order.SoTien,
                    TrangThai = "KhoiTao",
                    NgayTao = DateTime.UtcNow
                };
                db.Add(payment);
                await db.SaveChangesAsync();
            }
            await tx.CommitAsync();
        }
        // Không cấp mã khác khi lần tạo trước bị mất phản hồi.
        if (!firstAttempt)
        {
            PaymentStatus? remote = null;
            try { remote = await gateway.Get(payment.MaLenhThanhToan); }
            catch (PayOsRejectedException) when (payment.MaPaymentLink == null && payment.TrangThai == "KhoiTao")
            {
                // Chỉ thử lại theo thao tác của học viên, với cùng mã và hạn cũ.
            }
            if (remote != null)
                return await Resume(order, remote);
        }

        if (order.HetHanLuc <= DateTime.UtcNow)
            throw new InvalidOperationException("Đã quá hạn. Hãy kiểm tra thanh toán.");
        PaymentLink link;
        try
        {
            link = await gateway.Create(payment.MaLenhThanhToan, order.SoTien, order.MaDonHang, order.HetHanLuc);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            // payOS có thể đã nhận POST. Chỉ tra cứu lại một lần, không tự gửi POST lần hai.
            var remote = await gateway.Get(payment.MaLenhThanhToan);
            return await Resume(order, remote);
        }
        payment.MaPaymentLink = link.Id;
        payment.TrangThai = "ChoThanhToan";
        payment.NgayCapNhat = DateTime.UtcNow;
        await db.SaveChangesAsync();
        if (order.HetHanLuc <= DateTime.UtcNow)
            throw new InvalidOperationException("Đã quá hạn. Hãy kiểm tra thanh toán.");
        return link.Url;
    }

    private async Task<string> Resume(DonHang order, PaymentStatus remote)
    {
        await Apply(remote);
        if (remote.Status != "PENDING" || remote.AmountPaid != 0 || order.TrangThai != "ChoThanhToan"
            || order.HetHanLuc <= DateTime.UtcNow)
            throw new InvalidOperationException("Đã kiểm tra giao dịch. Vui lòng xem lại trạng thái đơn, không chuyển thêm tiền.");
        return "https://pay.payos.vn/web/" + Uri.EscapeDataString(remote.Id);
    }

    // Chỉ Admin đã xác minh độc lập trên kênh thu mới được xử lý từ màn hình chi tiết.
    public async Task ResolveUncreated(long id, long code, string admin)
    {
        var order = await db.DonHang.SingleOrDefaultAsync(x => x.MaDonHang == id);
        var payment = await db.GiaoDichThanhToan.SingleOrDefaultAsync(x => x.MaDonHang == id && x.MaLenhThanhToan == code);
        if (order == null || payment == null || order.TrangThai != "ChoThanhToan"
            || order.HetHanLuc > DateTime.UtcNow.AddMinutes(-2) || payment.TrangThai != "KhoiTao"
            || payment.MaPaymentLink != null || payment.DaXacMinh || payment.MaThamChieu != null
            || payment.ThoiDiemThanhToan != null || order.NgayThanhToan != null)
            throw new InvalidOperationException("Đơn không còn đủ điều kiện xử lý.");

        PaymentStatus remote;
        try { remote = await gateway.Get(code); }
        catch (PayOsRejectedException)
        {
            // Mã lỗi chung không chứng minh chưa nhận tiền. Chỉ ghi nhận xác nhận thủ công của Admin.
            // SaveChanges cập nhật cả hai rowversion trong cùng transaction, giữ lại lịch sử.
            order.TrangThai = "HetHan";
            payment.TrangThai = "HetHan";
            payment.NgayCapNhat = DateTime.UtcNow;
            payment.MaLoi = "ADMIN_NO_LINK";
            payment.ThongBao = $"Admin {admin} đã đối chiếu, không có liên kết và không nhận tiền.";
            await db.SaveChangesAsync();
            return;
        }
        // Nếu tìm thấy giao dịch, sử dụng kết quả thực tế kể cả khi Admin đã xác nhận.
        await Apply(remote);
    }
    public static bool ValidPaid(PaymentStatus status, GiaoDichThanhToan payment, DonHang order) => status.Status == "PAID" && status.OrderCode == payment.MaLenhThanhToan && status.Amount == order.SoTien && status.AmountPaid >= order.SoTien && payment.SoTien == order.SoTien && (payment.MaPaymentLink == null || payment.MaPaymentLink == status.Id);
    public async Task Refresh(long code)
    {
        var remote = await gateway.Get(code);
        await Apply(remote);
    }
    public async Task Apply(PaymentStatus remote)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var p = await db.GiaoDichThanhToan.SingleOrDefaultAsync(x => x.MaLenhThanhToan == remote.OrderCode);
        if (p == null)
            return;
        var o = await db.DonHang.SingleAsync(x => x.MaDonHang == p.MaDonHang);
        if (p.TrangThai == "ThanhCong")
        {
            await tx.CommitAsync();
            return;
        }
        if (remote.Amount != o.SoTien || p.SoTien != o.SoTien || (p.MaPaymentLink != null && remote.Id != p.MaPaymentLink))
            throw new InvalidOperationException("Dữ liệu thanh toán không khớp đơn hàng.");
        if (remote.Status is not ("PAID" or "PENDING" or "EXPIRED" or "CANCELLED")
            || (remote.Status == "PAID" && !ValidPaid(remote, p, o))
            || ((remote.Status is "EXPIRED" or "CANCELLED") && remote.AmountPaid > 0))
            throw new InvalidOperationException("Giao dịch cần đối soát. Không chuyển thêm tiền.");
        var now = DateTime.UtcNow;
        p.MaPaymentLink = remote.Id;
        p.NgayCapNhat = now;
        if (ValidPaid(remote, p, o))
        {
            if (await db.QuyenHoc.AnyAsync(x => x.MaHocVien == o.MaHocVien && x.MaKhoaHoc == o.MaKhoaHoc && x.MaDonHang != o.MaDonHang))
                throw new InvalidOperationException("Khóa học đã được cấp từ đơn khác. Quản trị viên cần đối soát khoản thu trùng.");
            p.TrangThai = "ThanhCong";
            p.DaXacMinh = true;
            p.PhuongThucXacMinh = "DoiSoat";
            p.NgayXacMinh = now;
            p.ThoiDiemThanhToan = now;
            p.MaThamChieu = "payos:" + remote.Id;
            o.TrangThai = "DaThanhToan";
            o.NgayThanhToan = now;
            if (!await db.QuyenHoc.AnyAsync(x => x.MaDonHang == o.MaDonHang))
                db.QuyenHoc.Add(new()
                {
                    MaHocVien = o.MaHocVien,
                    MaKhoaHoc = o.MaKhoaHoc,
                    MaDonHang = o.MaDonHang,
                    NgayCap = now,
                    NguonCap = "TuDong"
                });
        }
        else if (remote.Status == "PENDING")
        {
            p.TrangThai = "ChoThanhToan";
        }
        else if (remote.Status is "CANCELLED" or "EXPIRED")
        {
            p.TrangThai = remote.Status == "CANCELLED" ? "DaHuy" : "HetHan";
            o.TrangThai = p.TrangThai;
        }
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }
    public async Task Cancel(DonHang order)
    {
        if (order.TrangThai != "ChoThanhToan")
            return;
        var p = await db.GiaoDichThanhToan.SingleOrDefaultAsync(x => x.MaDonHang == order.MaDonHang);
        if (p != null)
        {
            await gateway.Cancel(p.MaLenhThanhToan);
            await Refresh(p.MaLenhThanhToan);
        }
        else
        {
            order.TrangThai = "DaHuy";
            await db.SaveChangesAsync();
        }
    }
}
