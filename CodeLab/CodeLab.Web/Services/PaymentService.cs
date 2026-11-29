using CodeLab.Web.Data;
using CodeLab.Web.Models;
using Microsoft.EntityFrameworkCore;
using System.Data;
namespace CodeLab.Web.Services;
public class PaymentService(CodeLabContext db, PayOsGateway gateway)
{
    public async Task<DonHang> Create(string user, int course)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var c = await db.KhoaHoc.SingleOrDefaultAsync(x => x.MaKhoaHoc == course && x.MoBan && x.HienThi) ?? throw new InvalidOperationException("Khóa học chưa mở bán.");
        if (await db.QuyenHoc.AnyAsync(x => x.MaHocVien == user && x.MaKhoaHoc == course))
            throw new InvalidOperationException("Bạn đã có quyền học, không cần mua lại.");
        var pending = await db.DonHang.SingleOrDefaultAsync(x => x.MaHocVien == user && x.MaKhoaHoc == course && x.TrangThai == "ChoThanhToan");
        if (pending != null)
        {
            await tx.CommitAsync();
            return pending;
        }
        var now = DateTime.UtcNow;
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
        if (!gateway.Configured)
            throw new InvalidOperationException("Chưa cấu hình payOS. Chưa có thanh toán nào được thực hiện.");
        GiaoDichThanhToan? payment;
        // Serialize the local reservation. Two clicks must reuse one remote order code.
        await using (var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable))
        {
            payment = await db.GiaoDichThanhToan.SingleOrDefaultAsync(x => x.MaDonHang == order.MaDonHang);
            if (payment == null)
            {
                if (order.HetHanLuc <= DateTime.UtcNow)
                    throw new InvalidOperationException("Đơn đã quá hạn. Hãy hủy đơn rồi tạo đơn mới.");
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
        if (payment.MaPaymentLink != null)
        {
            await Refresh(payment.MaLenhThanhToan);
            if (order.TrangThai != "ChoThanhToan")
                throw new InvalidOperationException("Đã cập nhật trạng thái đơn hàng.");
            return "https://pay.payos.vn/web/" + Uri.EscapeDataString(payment.MaPaymentLink);
        }
        PaymentStatus? recovered = null;
        try
        {
            recovered = await gateway.Get(payment.MaLenhThanhToan);
        }
        catch (InvalidOperationException) { /* Retry creation using the SAME code after an API rejection. */ }
        if (recovered != null)
        {
            if (recovered.Amount != order.SoTien || recovered.OrderCode != payment.MaLenhThanhToan)
                throw new InvalidOperationException("Dữ liệu thanh toán không khớp.");
            await Apply(recovered);
            if (order.TrangThai != "ChoThanhToan")
                throw new InvalidOperationException("Đã cập nhật trạng thái đơn hàng.");
            return "https://pay.payos.vn/web/" + Uri.EscapeDataString(recovered.Id);
        }
        if (order.HetHanLuc <= DateTime.UtcNow)
            throw new InvalidOperationException("Đơn đã quá hạn. Liên hệ quản trị để đối soát mã thanh toán trước khi tạo lại.");
        var link = await gateway.Create(payment.MaLenhThanhToan, order.SoTien, order.MaDonHang, order.HetHanLuc);
        payment.MaPaymentLink = link.Id;
        payment.TrangThai = "ChoThanhToan";
        payment.NgayCapNhat = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return link.Url;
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
