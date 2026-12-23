using CodeLab.Web.Data;
using CodeLab.Web.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace CodeLab.Web.Controllers;
// Mốc 13/11: chỉ xem danh sách, tìm kiếm, chi tiết và lộ trình.
public class HomeController : Controller
{
    private readonly CodeLabContext db;

    // ASP.NET Core truyền các dịch vụ đã đăng ký vào constructor để action sử dụng.
    public HomeController(CodeLabContext db)
    {
        this.db = db;
    }

    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Index(string? q, int? language, string? loc)
    {
        var user = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        bool hocVien = user != null && User.IsInRole("HocVien");
        ViewBag.Languages = await db.NgonNguLapTrinh.AsNoTracking().OrderBy(n => n.TenNgonNgu).ToListAsync();
        var quyen = db.QuyenHoc.Where(x => hocVien && x.MaHocVien == user);
        var bai = db.BaiGiang.Where(x => x.HienThi);
        var xong = db.HoanThanhBaiGiang.Where(x => hocVien && x.MaHocVien == user && x.DaHoanThanh);
        var rows = db.KhoaHoc.AsNoTracking().Where(x => x.HienThi ||
            (loc == "da-hoc" && quyen.Any(h => h.MaKhoaHoc == x.MaKhoaHoc)));
        if (!string.IsNullOrWhiteSpace(q)) rows = rows.Where(x => x.TenKhoaHoc.Contains(q.Trim()));
        if (language.HasValue) rows = rows.Where(x => x.MaNgonNgu == language);
        if (loc == "mien-phi") rows = rows.Where(x => x.HocPhi == 0);
        if (loc == "da-hoc") rows = rows.Where(x => quyen.Any(h => h.MaKhoaHoc == x.MaKhoaHoc));
        var ds = await rows.OrderByDescending(x => quyen.Any(h => h.MaKhoaHoc == x.MaKhoaHoc))
            .ThenBy(x => x.TenKhoaHoc).Select(k => new TheKhoaHoc(
                k.MaKhoaHoc, k.TenKhoaHoc, k.MoTaNgan, k.TrinhDo, k.HocPhi, k.MoBan, k.HinhDaiDien, k.MaNgonNgu,
                quyen.Any(h => h.MaKhoaHoc == k.MaKhoaHoc),
                bai.Count(g => g.MaKhoaHoc == k.MaKhoaHoc),
                db.BaiTap.Count(t => t.MaKhoaHoc == k.MaKhoaHoc && t.HienThi),
                bai.Count(g => g.MaKhoaHoc == k.MaKhoaHoc && xong.Any(h => h.MaBaiGiang == g.MaBaiGiang)),
                (from g in bai join c in db.ChuongHoc on g.MaChuong equals c.MaChuong
                 where g.MaKhoaHoc == k.MaKhoaHoc && quyen.Any(h => h.MaKhoaHoc == k.MaKhoaHoc)
                     && !xong.Any(h => h.MaBaiGiang == g.MaBaiGiang)
                 orderby c.ThuTu, g.ThuTu, g.MaBaiGiang select (int?)g.MaBaiGiang).FirstOrDefault(),
                xong.Where(h => h.MaKhoaHoc == k.MaKhoaHoc).Max(h => (DateTime?)h.TruyCapCuoiLuc)
            )).ToListAsync();
        return View(ds);
    }

    public async Task<IActionResult> ChiTiet(int id)
    {
        // Khóa đã ẩn vẫn cho học viên có quyền xem lộ trình.
        var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        bool coQuyen = userId != null && await db.QuyenHoc.AnyAsync(x => x.MaHocVien == userId && x.MaKhoaHoc == id);
        ViewBag.CoQuyen = coQuyen;
        bool laAdmin = User.IsInRole("Admin");
        var course = await db.KhoaHoc.AsNoTracking().FirstOrDefaultAsync(x => x.MaKhoaHoc == id && (x.HienThi || coQuyen || laAdmin));
        if (course == null) return NotFound();
        ViewBag.Chuong = await db.ChuongHoc.AsNoTracking().Where(x => x.MaKhoaHoc == id)
            .OrderBy(x => x.ThuTu).ToListAsync();
        ViewBag.Bai = await db.BaiGiang.AsNoTracking().Where(x => x.MaKhoaHoc == id && x.HienThi)
            .OrderBy(x => x.ThuTu)
            // Chỉ lấy trường cần cho lộ trình. Nội dung và video được tải ở action bài giảng sau khi xét quyền.
            .Select(x => new LessonOutline(x.MaBaiGiang, x.MaChuong, x.TenBaiGiang, x.ThuTu, x.HocThu)).ToListAsync();
        ViewBag.DaXong = coQuyen
            ? await db.HoanThanhBaiGiang.Where(h => h.MaKhoaHoc == id && h.MaHocVien == userId && h.DaHoanThanh)
                .Select(h => h.MaBaiGiang).ToListAsync()
            : new List<int>();
        ViewBag.SoTap = await db.BaiTap.CountAsync(t => t.MaKhoaHoc == id && t.HienThi);
        return View(course);
    }
    public IActionResult TuChoi() { Response.StatusCode = 403; return View(); }
    public IActionResult Loi() { Response.StatusCode = 500; return View(); }
}
