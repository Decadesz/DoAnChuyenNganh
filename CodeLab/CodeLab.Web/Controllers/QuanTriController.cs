using CodeLab.Web.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using CodeLab.Web.Data;
using Microsoft.EntityFrameworkCore;
namespace CodeLab.Web.Controllers;
// Chỉ tài khoản có vai trò Admin mới truy cập được phần này.
[Authorize(Roles = "Admin")]
public class QuanTriController : Controller
{
    private readonly UserManager<ApplicationUser> users;
    private readonly CodeLabContext db;

    // ASP.NET Core tự truyền UserManager và CodeLabContext
    // đã được đăng ký trong Program.cs vào Controller.
    public QuanTriController(UserManager<ApplicationUser> users,
                            CodeLabContext db)
    {
        this.users = users;
        this.db = db;
    }

    public IActionResult Index() => RedirectToAction(nameof(TaiKhoan));
    // async/await chờ thao tác I/O hoàn thành mà không giữ luồng xử lý trong lúc chờ.
    public async Task<IActionResult> TaiKhoan(string? q)
    {
        // Identity lấy danh sách tài khoản thuộc vai trò HocVien.
        var rows = await users.GetUsersInRoleAsync("HocVien");
        if (!string.IsNullOrWhiteSpace(q))
        {
            q = q.Trim();
            rows = rows.Where(x => x.HoTen.Contains(q, StringComparison.OrdinalIgnoreCase)
                || (x.Email ?? "").Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        return View(rows.OrderBy(x => x.Email).ToList());
    }
    [HttpPost]
    public async Task<IActionResult> Khoa(string id)
    {
        var user = await users.FindByIdAsync(id);
        if (user == null) return NotFound();
        // Chỉ đổi trạng thái học viên. Kiểm tra cả vai trò Admin và ID tài khoản đang đăng nhập.
        if (!await users.IsInRoleAsync(user, "HocVien") || await users.IsInRoleAsync(user, "Admin")
            || user.Id == User.FindFirstValue(ClaimTypes.NameIdentifier)) return Forbid();
        user.DaKhoa = !user.DaKhoa;
        var result = await users.UpdateAsync(user);
        // Đổi mã xác thực phiên để Identity có thể vô hiệu hóa cookie phát trước đó.
        if (result.Succeeded) await users.UpdateSecurityStampAsync(user);
        // Giữ thông báo qua lần chuyển trang kế tiếp để layout hiển thị.
        TempData["Message"] = result.Succeeded ? "Đã cập nhật tài khoản." : "Chưa lưu được thay đổi.";
        return RedirectToAction(nameof(TaiKhoan));
    }

    // Chỉ gỡ đợt khóa đăng nhập đang hiển thị, giữ nguyên cờ DaKhoa của Admin.
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MoKhoaTam(string id, long mocKhoa, string? q, string? loc)
    {
        if (string.IsNullOrWhiteSpace(id) || mocKhoa <= 0) return BadRequest();
        var user = await users.FindByIdAsync(id);
        if (user == null) return NotFound();
        if (user.Id == User.FindFirstValue(ClaimTypes.NameIdentifier)
            || !await users.IsInRoleAsync(user, "HocVien")
            || await users.IsInRoleAsync(user, "Admin"))
            return Forbid();

        if (!user.LockoutEnabled || user.LockoutEnd is not DateTimeOffset end
            || end <= DateTimeOffset.UtcNow || end.UtcDateTime.Ticks != mocKhoa)
        {
            TempData["Message"] = "Đợt khóa tạm đã hết hoặc đã thay đổi. Vui lòng kiểm tra lại danh sách.";
            return RedirectToAction(nameof(TaiKhoan), new { q, loc });
        }

        // Lưu hai giá trị trong một lần cập nhật Identity, có kiểm tra ConcurrencyStamp.
        user.LockoutEnd = null;
        user.AccessFailedCount = 0;
        var result = await users.UpdateAsync(user);
        if (!result.Succeeded)
            TempData["Message"] = "Chưa gỡ được khóa tạm. Vui lòng tải lại trang và thử lại.";
        else if (user.DaKhoa)
            TempData["Message"] = $"Đã gỡ khóa tạm cho {user.Email}. Tài khoản vẫn bị Admin khóa.";
        else
            TempData["Message"] = $"Đã gỡ khóa tạm cho {user.Email}. Học viên có thể đăng nhập lại ngay.";
        return RedirectToAction(nameof(TaiKhoan), new { q, loc });
    }

    // Hiển thị danh sách đơn hàng dành cho quản trị viên.
    public async Task<IActionResult> DonHang(string? tuKhoa,
                                             string? trangThai)
    {
        // AsNoTracking dùng khi chỉ đọc dữ liệu để hiển thị.
        var ds = db.DonHang.AsNoTracking();

        // Kiểm tra người dùng có nhập từ khóa tìm kiếm hay không.
        if (!string.IsNullOrWhiteSpace(tuKhoa))
        {
            tuKhoa = tuKhoa.Trim();

            // Tìm mã những học viên có họ tên hoặc email
            // chứa từ khóa mà Admin nhập.
            var maHocVien = await users.Users
                .Where(x => x.HoTen.Contains(tuKhoa)
                    || (x.Email != null && x.Email.Contains(tuKhoa)))
                .Select(x => x.Id)
                .ToListAsync();

            // Chuyển từ khóa sang số để tìm theo mã đơn hàng.
            // Nếu nhập chữ thì TryParse trả về false.
            bool laMaDon = long.TryParse(tuKhoa, out long maDon);

            ds = ds.Where(x =>
                (laMaDon && x.MaDonHang == maDon)
                || x.TenKhoaHocLucMua.Contains(tuKhoa)
                || maHocVien.Contains(x.MaHocVien));
        }

        // Lọc đơn hàng theo trạng thái thanh toán.
        if (!string.IsNullOrWhiteSpace(trangThai))
        {
            ds = ds.Where(x => x.TrangThai == trangThai);
        }

        // Sắp xếp đơn hàng mới nhất lên đầu.
        var danhSach = await ds
            .OrderByDescending(x => x.NgayTao)
            .ToListAsync();

        // Lấy danh sách mã học viên xuất hiện trong các đơn hàng.
        // Distinct loại bỏ các mã trùng nhau.
        var danhSachMa = danhSach
            .Select(x => x.MaHocVien)
            .Distinct()
            .ToList();

        // Lấy thông tin học viên để hiển thị họ tên và email.
        // Dictionary cho phép tìm học viên theo mã tài khoản.
        ViewBag.HocVien = await users.Users
            .AsNoTracking()
            .Where(x => danhSachMa.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id);

        // Giữ lại nội dung tìm kiếm sau khi tải lại trang.
        ViewBag.TuKhoa = tuKhoa;
        ViewBag.TrangThai = trangThai;

        return View(danhSach);
    }
}
