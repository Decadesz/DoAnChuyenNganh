using System.Security.Claims;
using CodeLab.Web.Data;
using CodeLab.Web.ViewModels;
using CodeLab.Web.Models;
using CodeLab.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace CodeLab.Web.Controllers;

[Authorize(Roles = "Admin,HocVien")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class LuyenTapController(CodeLabContext db, JDoodleService runner) : Controller
{
    private string U => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    // Vai trò lấy từ tài khoản đăng nhập. Không nhận cờ Admin từ form.
    private bool LaAdmin => User.IsInRole("Admin");

    private IQueryable<BaiTap> DuocLam()
    {
        var ds = db.BaiTap.AsNoTracking();
        if (LaAdmin) return ds;
        return ds.Where(b => b.HienThi && db.QuyenHoc.Any(q =>
            q.MaHocVien == U && q.MaKhoaHoc == b.MaKhoaHoc));
    }

    public async Task<IActionResult> Index(int id)
    {
        if (!LaAdmin && !await db.QuyenHoc.AnyAsync(x => x.MaHocVien == U && x.MaKhoaHoc == id))
            return Forbid();
        var khoa = await db.KhoaHoc.AsNoTracking().SingleOrDefaultAsync(x => x.MaKhoaHoc == id);
        if (khoa == null) return NotFound();
        ViewBag.DaGiai = LaAdmin ? new List<int>() : await db.BaiNop
            .Where(n => n.MaHocVien == U && n.MaKhoaHoc == id && n.TrangThai == "Accepted")
            .Select(n => n.MaBaiTap).Distinct().ToListAsync();
        ViewBag.Khoa = khoa;
        ViewBag.Chuong = await db.ChuongHoc.Where(x => x.MaKhoaHoc == id).OrderBy(x => x.ThuTu).ToListAsync();
        return View(await DuocLam().Where(x => x.MaKhoaHoc == id).OrderBy(x => x.ThuTu).ToListAsync());
    }

    private IQueryable<NgonNguLapTrinh> NgonNgu(int id) => db.NgonNguLapTrinh.Where(n => n.DangHoatDong
        && db.BaiTapNgonNgu.Any(x => x.MaBaiTap == id && x.MaNgonNgu == n.MaNgonNgu && x.DangSuDung));

    public async Task<IActionResult> Lam(int id, long? tuBaiNop = null)
    {
        var b = await DuocLam().SingleOrDefaultAsync(x => x.MaBaiTap == id);
        if (b == null) return NotFound();
        // Chỉ mở lại mã của chính học viên trong đúng bài còn quyền truy cập.
        if (tuBaiNop.HasValue && !LaAdmin)
        {
            var cu = await db.BaiNop.AsNoTracking()
                .Where(n => n.MaBaiNop == tuBaiNop.Value && n.MaHocVien == U && n.MaBaiTap == id && n.MaKhoaHoc == b.MaKhoaHoc)
                .Select(n => new { n.MaNguon, n.MaNgonNgu }).SingleOrDefaultAsync();
            if (cu == null) return NotFound();
            if (!await NgonNgu(id).AnyAsync(x => x.MaNgonNgu == cu.MaNgonNgu))
            {
                TempData["Message"] = "Ngôn ngữ của bài nộp này đã ngừng hỗ trợ. Bạn vẫn có thể xem mã trong kết quả.";
                return RedirectToAction(nameof(KetQua), new { id = tuBaiNop.Value });
            }
            ViewBag.Code = cu.MaNguon;
            ViewBag.Chon = cu.MaNgonNgu;
        }
        return await Form(b);
    }

    // Dùng lại DuocLam để kết quả cũ không mở đường dẫn khi quyền học đã bị thu hồi.
    private async Task<DieuHuongVm?> DieuHuong(int khoa, int id)
    {
        var ds = await (from b in DuocLam()
                        join c in db.ChuongHoc on b.MaChuong equals c.MaChuong
                        where b.MaKhoaHoc == khoa && b.HienThi
                        orderby c.ThuTu, c.MaChuong, b.ThuTu, b.MaBaiTap
                        select new MucDieuHuong(b.MaBaiTap, c.MaChuong, c.ThuTu, b.TenBaiTap))
                        .ToListAsync();
        var nav = DieuHuongVm.Tao(khoa, id, ds);
        if (nav == null || !nav.CuoiChuong) return nav;

        int thuTu = ds[nav.ViTri - 1].ThuTuChuong;
        int? giang = await (from g in db.BaiGiang
                            join c in db.ChuongHoc on g.MaChuong equals c.MaChuong
                            where g.MaKhoaHoc == khoa && g.HienThi && c.ThuTu > thuTu
                            orderby c.ThuTu, c.MaChuong, g.ThuTu, g.MaBaiGiang
                            select (int?)g.MaBaiGiang).FirstOrDefaultAsync();
        return nav with { BaiKhac = giang };
    }

    private async Task<IActionResult> Form(BaiTap b)
    {
        ViewBag.DieuHuong = await DieuHuong(b.MaKhoaHoc, b.MaBaiTap);
        var languages = await NgonNgu(b.MaBaiTap).OrderBy(n => n.MaNgonNgu).ToListAsync();
        var custom = await db.BaiTapNgonNgu.AsNoTracking()
            .Where(x => x.MaBaiTap == b.MaBaiTap && x.DangSuDung)
            .ToDictionaryAsync(x => x.MaNgonNgu, x => x.MaNguonMau);
        ViewBag.MaMau = languages.ToDictionary(n => n.MaNgonNgu, n =>
            string.IsNullOrWhiteSpace(custom.GetValueOrDefault(n.MaNgonNgu))
                ? KhungCode.MacDinh(n.MaJDoodle) : custom[n.MaNgonNgu]!);
        ViewBag.NguoiLam = U;
        ViewBag.NgonNgu = languages;
        ViewBag.Mau = await db.TruongHopKiemThu.AsNoTracking()
            .Where(x => x.MaBaiTap == b.MaBaiTap && x.DangSuDung && x.LaTestMau).OrderBy(x => x.ThuTu).ToListAsync();
        return View("Lam", b);
    }

    [HttpPost, EnableRateLimiting("chambai")]
    public async Task<IActionResult> Nop(int id, int maNgonNgu, string maNguon, string thaoTac)
    {
        var b = await DuocLam().SingleOrDefaultAsync(x => x.MaBaiTap == id);
        if (b == null) return NotFound();
        bool chamThu = LaAdmin;
        // Không để học viên giả thao tác chấm thử hay Admin tạo bài nộp thật.
        if (thaoTac != "mau" && thaoTac != (chamThu ? "chamthu" : "nop")) return Forbid();
        ViewBag.Code = maNguon;
        ViewBag.Chon = maNgonNgu;
        var lang = await NgonNgu(id).SingleOrDefaultAsync(x => x.MaNgonNgu == maNgonNgu);
        if (lang == null || string.IsNullOrWhiteSpace(maNguon) || maNguon.Length > 50000)
        {
            ModelState.AddModelError("", "Chọn ngôn ngữ và nhập mã nguồn từ 1 đến 50.000 ký tự.");
            return await Form(b);
        }
        if (!runner.Configured)
        {
            ModelState.AddModelError("", "Máy chủ chưa cấu hình JDoodle. Bài chưa được gửi.");
            return await Form(b);
        }
        bool mau = thaoTac == "mau";
        var tests = await db.TruongHopKiemThu.AsNoTracking().Where(x => x.MaBaiTap == id && x.DangSuDung && x.LaTestMau == mau)
            .OrderBy(x => x.ThuTu).Select(x => new KetQuaKiemThu
            {
                MaTest = x.MaTest,
                MaBaiTap = id,
                ThuTuLucCham = x.ThuTu,
                DauVaoLucCham = x.DauVao,
                DauRaMongDoiLucCham = x.DauRaMongDoi,
                DiemToiDaLucCham = x.Diem,
                TrangThai = "ChoCham"
            }).ToListAsync();
        decimal toiDa = tests.Sum(x => x.DiemToiDaLucCham);
        if (tests.Count == 0 || (!mau && !chamThu && toiDa != 100))
        {
            ModelState.AddModelError("", mau ? "Chưa có test mẫu." : chamThu ? "Hãy thêm ít nhất một test chấm ẩn đang dùng." : "Bộ test chấm phải có đúng 100 điểm.");
            return await Form(b);
        }
        var now = DateTime.UtcNow;
        var nop = new BaiNop
        {
            MaHocVien = U,
            MaKhoaHoc = b.MaKhoaHoc,
            MaBaiTap = id,
            MaNgonNgu = maNgonNgu,
            MaNguon = maNguon,
            MaJDoodleLucNop = lang.MaJDoodle,
            PhienBanJDoodleLucNop = lang.PhienBanJDoodle,
            KieuSoSanhLucNop = b.KieuSoSanh,
            GioiHanThoiGianMsLucNop = b.GioiHanThoiGianMs,
            GioiHanBoNhoKBLucNop = b.GioiHanBoNhoKB,
            TrangThai = "DangCham",
            NgayNop = now,
            BatDauCham = now,
            TongTestCham = tests.Count
        };
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        if (mau)
        {
            var results = new List<LanChay>();
            foreach (var test in tests)
            {
                var run = await runner.Chay(nop, test, timeout.Token);
                results.Add(run);
                if (run.TrangThai == "ServiceError") break;
            }
            ViewBag.KetQuaMau = results;
            return await Form(b);
        }

        // Admin chạy cùng thuật toán với học viên, nhưng các đối tượng chỉ sống trong bộ nhớ.
        if (chamThu)
        {
            await Cham(nop, tests, timeout.Token);
            ViewBag.DieuHuong = await DieuHuong(b.MaKhoaHoc, b.MaBaiTap);
            ViewBag.ChamThu = true;
            ViewBag.TenBaiTap = b.TenBaiTap;
            ViewBag.ToiDa = toiDa;
            ViewBag.ChiTietThu = tests;
            ViewBag.Test = tests.Select(t => new DongCham(t.TrangThai, t.DiemDat,
                t.DiemToiDaLucCham, t.ThoiGianMs, t.BoNhoKB)).ToList();
            return View("KetQua", nop);
        }

        // Chụp bộ test và cấu hình trước khi chấm. Không giữ giao dịch SQL trong lúc gọi API.
        await using (var tx = await db.Database.BeginTransactionAsync())
        {
            db.BaiNop.Add(nop);
            await db.SaveChangesAsync();
            foreach (var t in tests) t.MaBaiNop = nop.MaBaiNop;
            db.KetQuaKiemThu.AddRange(tests);
            await db.SaveChangesAsync();
            await tx.CommitAsync();
        }
        await Cham(nop, tests, timeout.Token);
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(KetQua), new { id = nop.MaBaiNop });
    }

    // Hàm tính điểm không gọi db.Add hoặc SaveChanges.
    private async Task Cham(BaiNop nop, List<KetQuaKiemThu> tests, CancellationToken token)
    {
        bool loi = false;
        foreach (var t in tests)
        {
            if (loi) { t.TrangThai = "ServiceError"; t.ThongBaoLoi = "Dừng do lỗi dịch vụ."; continue; }
            var run = await runner.Chay(nop, t, token);
            t.TrangThai = run.TrangThai;
            t.ThoiGianMs = run.Ms;
            t.BoNhoKB = run.KB;
            if (LaAdmin || run.TrangThai != "ServiceError") t.DauRaThucTe = run.Output;
            if (run.TrangThai == "ServiceError")
            {
                loi = true;
                t.ThongBaoLoi = "Không xác nhận được kết quả từ JDoodle.";
                continue;
            }
            t.DiemDat = t.TrangThai == "Passed" ? t.DiemToiDaLucCham : 0;
        }
        nop.SoTestDat = tests.Count(x => x.TrangThai == "Passed");
        nop.KetThucCham = DateTime.UtcNow;
        nop.ThoiGianMs = tests.Max(x => x.ThoiGianMs);
        nop.BoNhoKB = tests.Max(x => x.BoNhoKB);
        nop.TrangThai = loi ? "ServiceError" : tests.FirstOrDefault(x => x.TrangThai != "Passed")?.TrangThai ?? "Accepted";
        nop.Diem = loi ? null : tests.Sum(x => x.DiemDat);
        if (loi) nop.ThongBaoLoi = "Chưa chấm đủ các test. Hãy kiểm tra mã bằng test mẫu rồi thử lại.";
    }

    // Trở về trình soạn thảo qua POST để mã nguồn không nằm trên URL.
    [Authorize(Roles = "Admin"), HttpPost]
    public async Task<IActionResult> SuaMaThu(int id, int maNgonNgu, string maNguon)
    {
        var b = await DuocLam().SingleOrDefaultAsync(x => x.MaBaiTap == id);
        if (b == null) return NotFound();
        if (string.IsNullOrWhiteSpace(maNguon) || maNguon.Length > 50000) return BadRequest();
        ViewBag.Code = maNguon;
        ViewBag.Chon = maNgonNgu;
        return await Form(b);
    }

    [Authorize(Roles = "HocVien"), HttpGet]
    public async Task<IActionResult> KetQua(long id)
    {
        var nop = await db.BaiNop.AsNoTracking().SingleOrDefaultAsync(x => x.MaBaiNop == id && x.MaHocVien == U);
        if (nop == null) return NotFound();
        // Bài đã ẩn vẫn xem được kết quả cũ của chính mình, không hiện nút Làm lại.
        var nav = await DieuHuong(nop.MaKhoaHoc, nop.MaBaiTap);
        ViewBag.DieuHuong = nav;
        ViewBag.ChoLamLai = nav != null;
        // Chỉ lấy thông tin được công khai. Không trả input, đáp án hay stdout của test ẩn.
        ViewBag.Test = await db.KetQuaKiemThu.Where(x => x.MaBaiNop == id).OrderBy(x => x.ThuTuLucCham)
            .Select(x => new DongCham(x.TrangThai, x.DiemDat, x.DiemToiDaLucCham, x.ThoiGianMs, x.BoNhoKB)).ToListAsync();
        return View(nop);
    }
}

public record DongCham(string TrangThai, decimal? Diem, decimal ToiDa, decimal? Ms, decimal? KB);
