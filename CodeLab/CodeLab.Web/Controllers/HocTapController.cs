using CodeLab.Web.Data;
using CodeLab.Web.Models;
using CodeLab.Web.ViewModels;
using CodeLab.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
namespace CodeLab.Web.Controllers;
[Authorize]
public class HocTapController : Controller
{
    private readonly CodeLabContext db;
    private readonly AccessService access;

    // ASP.NET Core truyền các dịch vụ đã đăng ký vào constructor để action sử dụng.
    public HocTapController(CodeLabContext db, AccessService access)
    {
        this.db = db;
        this.access = access;
    }

    // NameIdentifier là mã tài khoản do Identity đặt khi đăng nhập.
    private string U => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    // async/await chờ thao tác I/O hoàn thành mà không giữ luồng xử lý trong lúc chờ.
    [AllowAnonymous]
    public async Task<IActionResult> BaiGiang(int id)
    {
        // Nếu chưa đăng nhập thì userId = null, còn nếu đã đăng nhập thì userId là mã tài khoản.
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!User.IsInRole("Admin") && !await access.Lesson(userId, id))
            return userId == null ? Challenge() : Forbid();
        
        var bai = await db.BaiGiang.FindAsync(id);
        if (bai == null)
            return NotFound();
        var taiLieu = await db.TaiLieu
            .Where(t => t.MaBaiGiang == id)
            .ToListAsync();
        // Kiểm tra xem học viên đã hoàn thành bài giảng hay chưa để hiển thị nút "Đã hoàn thành".
        bool daHoanThanh = userId != null && await db.HoanThanhBaiGiang
            .AnyAsync(h => h.MaHocVien == userId &&
                           h.MaBaiGiang == id &&
                           h.DaHoanThanh);

        // Học thử chỉ được duyệt những bài công khai cho học thử.
        bool daDangKy = userId != null && await access.Enrolled(userId, bai.MaKhoaHoc);
        bool admin = User.IsInRole("Admin");
        var ds = await (from g in db.BaiGiang.AsNoTracking()
                        join c in db.ChuongHoc on g.MaChuong equals c.MaChuong
                        where g.MaKhoaHoc == bai.MaKhoaHoc && g.HienThi
                            && (admin || daDangKy || g.HocThu)
                        orderby c.ThuTu, c.MaChuong, g.ThuTu, g.MaBaiGiang
                        select new MucDieuHuong(g.MaBaiGiang, c.MaChuong, c.ThuTu, g.TenBaiGiang))
                        .ToListAsync();
        var nav = DieuHuongVm.Tao(bai.MaKhoaHoc, id, ds);
        if (nav != null && nav.CuoiChuong && (admin || (daDangKy && User.IsInRole("HocVien"))))
        {
            int? tap = await db.BaiTap.Where(t => t.MaKhoaHoc == bai.MaKhoaHoc
                    && t.MaChuong == bai.MaChuong && t.HienThi)
                .OrderBy(t => t.ThuTu).ThenBy(t => t.MaBaiTap)
                .Select(t => (int?)t.MaBaiTap).FirstOrDefaultAsync();
            nav = nav with { BaiKhac = tap };
        }
        ViewBag.DanhMuc = ds;
        ViewBag.DieuHuong = nav;
        ViewBag.CoTheHoanThanh = daDangKy && bai.HienThi && !admin;
        return View(new LessonPage(bai, taiLieu, daHoanThanh));
    }
    [HttpPost]
    public async Task<IActionResult> HoanThanh(int id)
    {
        var l = await db.BaiGiang.FindAsync(id);

        if (l == null)
            return NotFound();

        // Kiểm tra bài giảng có được phép truy cập hay không.
        if (!await access.Lesson(U, id))
            return Forbid();

        // Chỉ học viên đã có quyền học khóa này
        // mới được xác nhận hoàn thành bài giảng.
        if (!await access.Enrolled(U, l.MaKhoaHoc))
        {
            TempData["Message"] =
                "Bạn cần đăng ký khóa học để đánh dấu hoàn thành.";

            return RedirectToAction(nameof(BaiGiang), new { id });
        }
        // FindAsync đọc theo khóa ghép gồm mã học viên và mã bài.
        var r = await db.HoanThanhBaiGiang.FindAsync(U, id);
        // Gửi xác nhận lần nữa thì quay lại bài và giữ thời điểm hoàn thành cũ.
        if (r?.DaHoanThanh == true) return RedirectToAction(nameof(BaiGiang), new { id });
        // Lưu theo giờ UTC để các mốc thời gian nhất quán giữa các máy chủ.
        var now = DateTime.UtcNow;
        if (r == null)
        {
            r = new()
            {
                MaHocVien = U,
                MaBaiGiang = id,
                MaKhoaHoc = l.MaKhoaHoc,
                TruyCapDauLuc = now
            };
            db.Add(r);
        }
        r.TruyCapCuoiLuc = now;
        r.DaHoanThanh = true;
        r.HoanThanhLuc = now;
        try
        {
            await db.SaveChangesAsync();
        }
        // Giữ thông báo qua lần chuyển trang kế tiếp để layout hiển thị.
        catch (DbUpdateException) { TempData["Message"] = "Bài giảng vừa được cập nhật. Hãy tải lại trang."; }
        return RedirectToAction(nameof(BaiGiang), new
        {
            id
        });
    }
}
