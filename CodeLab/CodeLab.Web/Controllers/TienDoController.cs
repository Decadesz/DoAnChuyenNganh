using System.Security.Claims;
using CodeLab.Web.Data;
using CodeLab.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CodeLab.Web.Controllers;

[Authorize(Roles = "HocVien")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class TienDoController(CodeLabContext db) : Controller
{
    private string U => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    public async Task<IActionResult> Index()
    {
        var user = U;
        // Chỉ lấy khóa đã có quyền. Không phụ thuộc vào việc khóa còn mở bán.
        var quyen = db.QuyenHoc.AsNoTracking().Where(q => q.MaHocVien == user);
        var khoa = await (from q in quyen
                          join k in db.KhoaHoc on q.MaKhoaHoc equals k.MaKhoaHoc
                          orderby q.NgayCap descending, k.MaKhoaHoc
                          select new { k.MaKhoaHoc, k.TenKhoaHoc }).ToListAsync();
        if (khoa.Count == 0) return View(new List<TienDoKhoa>());

        var ids = quyen.Select(q => q.MaKhoaHoc);
        var chuong = await db.ChuongHoc.AsNoTracking().Where(c => ids.Contains(c.MaKhoaHoc))
            .OrderBy(c => c.ThuTu).ToListAsync();
        // Nạp theo nhóm, không truy vấn SQL riêng cho từng chương.
        var bai = await db.BaiGiang.Where(g => ids.Contains(g.MaKhoaHoc)).OrderBy(g => g.ThuTu)
            .Select(g => new
            {
                g.MaChuong, g.MaBaiGiang, g.TenBaiGiang, g.BatBuoc, g.HienThi,
                Xong = db.HoanThanhBaiGiang.Any(h => h.MaHocVien == user && h.MaBaiGiang == g.MaBaiGiang && h.DaHoanThanh)
            }).ToListAsync();
        var nop = db.BaiNop.Where(n => n.MaHocVien == user);
        var tap = await db.BaiTap.Where(t => ids.Contains(t.MaKhoaHoc)).OrderBy(t => t.ThuTu)
            .Select(t => new
            {
                t.MaChuong, t.MaBaiTap, t.TenBaiTap, t.BatBuoc, t.HienThi,
                Xong = nop.Any(n => n.MaBaiTap == t.MaBaiTap && n.TrangThai == "Accepted"),
                Diem = nop.Where(n => n.MaBaiTap == t.MaBaiTap).Max(n => n.Diem)
            }).ToListAsync();

        var theoKhoa = chuong.ToLookup(c => c.MaKhoaHoc);
        var giangTheoChuong = bai.ToLookup(g => g.MaChuong);
        var tapTheoChuong = tap.ToLookup(t => t.MaChuong);
        var ketQua = new List<TienDoKhoa>();
        foreach (var k in khoa)
        {
            var ds = new List<TienDoChuong>();
            foreach (var c in theoKhoa[k.MaKhoaHoc])
            {
                // Giữ điều kiện bắt buộc của nội dung ẩn nhưng không trả tên hay liên kết.
                var muc = giangTheoChuong[c.MaChuong].Select(g => new MucHoc(
                    g.HienThi ? g.MaBaiGiang : 0, g.HienThi ? g.TenBaiGiang : "", false,
                    g.BatBuoc, g.Xong, g.HienThi, null)).ToList();
                muc.AddRange(tapTheoChuong[c.MaChuong].Select(t => new MucHoc(
                    t.HienThi ? t.MaBaiTap : 0, t.HienThi ? t.TenBaiTap : "", true,
                    t.BatBuoc, t.Xong, t.HienThi, t.HienThi ? t.Diem : null)));
                ds.Add(new TienDoChuong(c.TenChuong, muc));
            }
            ketQua.Add(new TienDoKhoa(k.MaKhoaHoc, k.TenKhoaHoc, ds));
        }
        return View(ketQua);
    }

    public async Task<IActionResult> LichSu(int? khoa, string? tim, string? loc, int trang = 1)
    {
        const int kichThuoc = 10;
        var user = U;
        // Không nhận mã học viên từ URL.
        var ds = db.BaiNop.AsNoTracking().Where(n => n.MaHocVien == user);
        var danhMuc = await db.KhoaHoc.Where(k => db.QuyenHoc.Any(q => q.MaHocVien == user && q.MaKhoaHoc == k.MaKhoaHoc)
            || db.BaiNop.Any(n => n.MaHocVien == user && n.MaKhoaHoc == k.MaKhoaHoc))
            .OrderBy(k => k.TenKhoaHoc).ToDictionaryAsync(k => k.MaKhoaHoc, k => k.TenKhoaHoc);
        if (khoa.HasValue) ds = ds.Where(n => n.MaKhoaHoc == khoa.Value);
        tim = tim?.Trim();
        if (!string.IsNullOrEmpty(tim))
            ds = ds.Where(n => db.BaiTap.Any(t => t.MaBaiTap == n.MaBaiTap && t.TenBaiTap.Contains(tim)));
        ds = loc switch
        {
            "dat" => ds.Where(n => n.TrangThai == "Accepted"),
            "chua" => ds.Where(n => n.Diem != null && n.TrangThai != "Accepted"),
            "loi" => ds.Where(n => n.TrangThai == "ServiceError"),
            "cho" => ds.Where(n => n.TrangThai == "DangCham" || n.TrangThai == "ChoCham"),
            _ => ds
        };
        int tong = await ds.CountAsync();
        int soTrang = Math.Max(1, (int)Math.Ceiling(tong / (double)kichThuoc));
        trang = Math.Clamp(trang, 1, soTrang);
        var lanNop = await (from n in ds
                            join b in db.BaiTap on n.MaBaiTap equals b.MaBaiTap
                            join k in db.KhoaHoc on n.MaKhoaHoc equals k.MaKhoaHoc
                            join l in db.NgonNguLapTrinh on n.MaNgonNgu equals l.MaNgonNgu
                            orderby n.NgayNop descending, n.MaBaiNop descending
                            select new LanNop(n.MaBaiNop, n.MaBaiTap, b.TenBaiTap, k.TenKhoaHoc,
                                l.TenNgonNgu, n.NgayNop, n.TrangThai, n.Diem, n.SoTestDat, n.TongTestCham,
                                b.HienThi && db.QuyenHoc.Any(q => q.MaHocVien == user && q.MaKhoaHoc == n.MaKhoaHoc)))
                            .Skip((trang - 1) * kichThuoc).Take(kichThuoc).ToListAsync();
        return View(new LichSuVm { Khoa = khoa, Tim = tim, Loc = loc, Trang = trang, Tong = tong,
            SoTrang = soTrang, KhoaHoc = danhMuc, DanhSach = lanNop });
    }
}
