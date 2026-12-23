using CodeLab.Web.Data;
using CodeLab.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;

namespace CodeLab.Web.Controllers;

// Dùng cùng điều kiện khi vẽ danh sách và khi xử lý POST, kể cả các liên kết đã tắt.
internal static class ChoXoa
{
    internal static IQueryable<KhoaHoc> Khoa(CodeLabContext db) => db.KhoaHoc.Where(k =>
        !db.ChuongHoc.Any(c => c.MaKhoaHoc == k.MaKhoaHoc) &&
        !db.BaiGiang.Any(b => b.MaKhoaHoc == k.MaKhoaHoc) &&
        !db.BaiTap.Any(b => b.MaKhoaHoc == k.MaKhoaHoc) &&
        !db.DonHang.Any(d => d.MaKhoaHoc == k.MaKhoaHoc) &&
        !db.QuyenHoc.Any(q => q.MaKhoaHoc == k.MaKhoaHoc) &&
        !db.HoanThanhBaiGiang.Any(h => h.MaKhoaHoc == k.MaKhoaHoc) &&
        !db.BaiNop.Any(n => n.MaKhoaHoc == k.MaKhoaHoc));

    internal static IQueryable<ChuongHoc> Chuong(CodeLabContext db) => db.ChuongHoc.Where(c =>
        !db.BaiGiang.Any(b => b.MaChuong == c.MaChuong) &&
        !db.BaiTap.Any(b => b.MaChuong == c.MaChuong));

    internal static IQueryable<BaiGiang> BaiGiang(CodeLabContext db) => db.BaiGiang.Where(b =>
        !db.TaiLieu.Any(t => t.MaBaiGiang == b.MaBaiGiang) &&
        !db.HoanThanhBaiGiang.Any(h => h.MaBaiGiang == b.MaBaiGiang));

    internal static IQueryable<BaiTap> BaiTap(CodeLabContext db) => db.BaiTap.Where(b =>
        !db.BaiTapNgonNgu.Any(n => n.MaBaiTap == b.MaBaiTap) &&
        !db.TruongHopKiemThu.Any(t => t.MaBaiTap == b.MaBaiTap) &&
        !db.BaiNop.Any(n => n.MaBaiTap == b.MaBaiTap) &&
        !db.KetQuaKiemThu.Any(k => k.MaBaiTap == b.MaBaiTap));

    // Bài đang công khai phải giữ đủ 100 điểm.
    internal static IQueryable<TruongHopKiemThu> Test(CodeLabContext db) => db.TruongHopKiemThu.Where(t =>
        !db.KetQuaKiemThu.Any(k => k.MaTest == t.MaTest) &&
        db.BaiTap.Any(b => b.MaBaiTap == t.MaBaiTap && (!b.HienThi || !t.DangSuDung || t.LaTestMau)));
}

[Authorize(Roles = "Admin")]
public class XoaController(CodeLabContext db, IWebHostEnvironment env, ILogger<XoaController> log) : Controller
{
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ThucHien(string loai, int id, string? quayLai, string? phienBan)
    {
        if (id <= 0) return BadRequest();
        IActionResult Ve() => Url.IsLocalUrl(quayLai) ? LocalRedirect(quayLai!) : RedirectToAction("Index", "QuanTri");
        const string blocked = "Không thể xóa. Dữ liệu đã thay đổi, không còn tồn tại hoặc đang được sử dụng.";
        string? path = null;
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
            object? row;
            switch (loai)
            {
                case "KhoaHoc": row = await ChoXoa.Khoa(db).SingleOrDefaultAsync(x => x.MaKhoaHoc == id); break;
                case "ChuongHoc": row = await ChoXoa.Chuong(db).SingleOrDefaultAsync(x => x.MaChuong == id); break;
                case "BaiTap": row = await ChoXoa.BaiTap(db).SingleOrDefaultAsync(x => x.MaBaiTap == id); break;
                case "BaiGiang":
                    var lesson = await ChoXoa.BaiGiang(db).SingleOrDefaultAsync(x => x.MaBaiGiang == id);
                    row = lesson;
                    if (lesson?.DuongDanVideo is string video && video.StartsWith("video/", StringComparison.Ordinal)
                        && !await db.BaiGiang.AnyAsync(x => x.MaBaiGiang != id && x.DuongDanVideo == video))
                        path = Tep("Video", video[6..]);
                    break;
                case "TaiLieu":
                    var doc = await db.TaiLieu.SingleOrDefaultAsync(x => x.MaTaiLieu == id);
                    row = doc;
                    if (doc != null && !await db.TaiLieu.AnyAsync(x => x.MaTaiLieu != id && x.DuongDanLuu == doc.DuongDanLuu))
                        path = Tep("TaiLieu", doc.DuongDanLuu);
                    break;
                case "Test":
                    var test = await ChoXoa.Test(db).SingleOrDefaultAsync(x => x.MaTest == id);
                    row = test;
                    if (test != null)
                    {
                        var bai = await db.BaiTap.SingleAsync(x => x.MaBaiTap == test.MaBaiTap);
                        if (Convert.ToBase64String(bai.RowVersion) != phienBan) row = null;
                        else
                        {
                            bai.NgayCapNhat = DateTime.UtcNow;
                            db.Entry(bai).Property(x => x.NgayCapNhat).IsModified = true;
                        }
                    }
                    break;
                default: return BadRequest();
            }
            if (row == null)
            {
                TempData["Message"] = blocked;
                return Ve();
            }
            db.Remove(row);
            await db.SaveChangesAsync();
            await tx.CommitAsync();
        }
        catch (Exception ex) when (ex is DbUpdateException or SqlException)
        {
            log.LogWarning(ex, "Không xóa được {Loai} {Id}", loai, id);
            TempData["Message"] = "Không thể xóa. Hãy tải lại trang và kiểm tra các liên kết dữ liệu.";
            return Ve();
        }

        TempData["Message"] = "Đã xóa thành công.";
        if (path != null)
        {
            try { System.IO.File.Delete(path); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                log.LogWarning(ex, "Cần dọn tệp {Path}", path);
                TempData["Message"] = "Đã xóa bản ghi nhưng chưa dọn được tệp trên máy chủ.";
            }
        }
        return Ve();
    }

    private string? Tep(string folder, string name)
    {
        var ext = Path.GetExtension(name).ToLowerInvariant();
        if (folder == "Video" ? ext != ".mp4" : ext is not (".pdf" or ".txt" or ".docx" or ".xlsx" or ".pptx" or ".zip"))
            return null;
        if (name.Length != 32 + ext.Length || !Guid.TryParseExact(name[..32], "N", out _)) return null;
        return Path.Combine(env.ContentRootPath, "App_Data", folder, name);
    }
}
