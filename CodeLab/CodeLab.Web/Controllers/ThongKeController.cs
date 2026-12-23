using CodeLab.Web.Data;
using CodeLab.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CodeLab.Web.Controllers;

[Authorize(Roles = "Admin")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class ThongKeController(CodeLabContext db, AuthDbContext auth) : Controller
{
    public async Task<IActionResult> Index(int? nam, int thang = 0)
    {
        var homNay = DateTime.UtcNow.AddHours(7);
        int year = nam ?? homNay.Year;
        if (!ModelState.IsValid || year < 2 || year > 9998 || thang < 0 || thang > 12)
            return BadRequest("Kiểm tra lại tháng và năm.");

        // Mốc 00:00 giờ Việt Nam tương ứng 17:00 UTC ngày hôm trước. Đầu kỳ lấy, cuối kỳ bỏ.
        int dauThang = thang == 0 ? 1 : thang;
        int soThang = thang == 0 ? 12 : 1;
        var dauKy = new DateTime(year, dauThang, 1);
        var tu = dauKy.AddHours(-7);
        // Tính cuối kỳ từ đầu tháng địa phương để không lệch khi hai tháng có độ dài khác nhau.
        var den = dauKy.AddMonths(soThang).AddHours(-7);

        // Đếm tài khoản hiện mang vai trò HocVien, kể cả tài khoản bị khóa.
        var roleIds = auth.Roles.Where(r => r.NormalizedName == "HOCVIEN").Select(r => r.Id);
        var hocVien = auth.Users.AsNoTracking().Where(u => auth.UserRoles.Any(ur =>
            ur.UserId == u.Id && roleIds.Contains(ur.RoleId)));
        var moi = await hocVien.Where(u => u.NgayTao >= tu && u.NgayTao < den)
            .GroupBy(u => u.NgayTao.AddHours(7).Month)
            .Select(g => new { Thang = g.Key, So = g.Count() }).ToDictionaryAsync(x => x.Thang, x => x.So);

        // Mỗi đơn được tính một lần theo ngày thanh toán. Không nối bảng giao dịch.
        var don = db.DonHang.AsNoTracking().Where(d => d.TrangThai == "DaThanhToan"
            && d.NgayThanhToan.HasValue && d.NgayThanhToan.Value >= tu && d.NgayThanhToan.Value < den);
        var thangDb = await don.GroupBy(d => d.NgayThanhToan!.Value.AddHours(7).Month)
            .Select(g => new
            {
                Thang = g.Key, Thu = g.Sum(d => d.SoTien),
                Don = g.Count(d => d.SoTien > 0), MienPhi = g.Count(d => d.SoTien == 0)
            }).ToDictionaryAsync(x => x.Thang);

        var vm = new ThongKeVm
        {
            Nam = year, Thang = thang,
            TongHocVien = await hocVien.CountAsync(),
            BiKhoa = await hocVien.CountAsync(u => u.DaKhoa),
            NguoiMua = await don.Where(d => d.SoTien > 0).Select(d => d.MaHocVien).Distinct().CountAsync()
        };
        for (int i = dauThang; i < dauThang + soThang; i++)
        {
            thangDb.TryGetValue(i, out var x);
            vm.TheoThang.Add(new DongThang(i, x?.Thu ?? 0, x?.Don ?? 0, x?.MienPhi ?? 0, moi.GetValueOrDefault(i)));
        }

        var chiaKhoa = await don.GroupBy(d => d.MaKhoaHoc)
            .Select(g => new
            {
                Ma = g.Key, Thu = g.Sum(d => d.SoTien),
                Mua = g.Where(d => d.SoTien > 0).Select(d => d.MaHocVien).Distinct().Count(),
                Don = g.Count(d => d.SoTien > 0), MienPhi = g.Count(d => d.SoTien == 0)
            }).ToListAsync();
        var ten = await db.KhoaHoc.Where(k => don.Any(d => d.MaKhoaHoc == k.MaKhoaHoc))
            .ToDictionaryAsync(k => k.MaKhoaHoc, k => k.TenKhoaHoc);
        vm.TheoKhoa = chiaKhoa.OrderByDescending(x => x.Thu).ThenBy(x => x.Ma)
            .Select(x => new DongKhoa(ten.GetValueOrDefault(x.Ma) ?? $"Khóa #{x.Ma}", x.Mua, x.Don, x.MienPhi, x.Thu)).ToList();
        return View(vm);
    }
}
