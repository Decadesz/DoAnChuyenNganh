using CodeLab.Web.Data;
using CodeLab.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CodeLab.Web.Controllers;

[Authorize(Roles = "Admin")]
public class BaiTapController(CodeLabContext db) : Controller
{
    public async Task<IActionResult> Index()
    {
        ViewBag.Chuong = await (from c in db.ChuongHoc
                                join k in db.KhoaHoc on c.MaKhoaHoc equals k.MaKhoaHoc
                                select new { c.MaChuong, Ten = k.TenKhoaHoc + " - " + c.TenChuong }).ToDictionaryAsync(x => x.MaChuong, x => x.Ten);
        ViewBag.DuocXoa = (await ChoXoa.BaiTap(db).Select(x => x.MaBaiTap).ToListAsync()).ToHashSet();
        return View(await db.BaiTap.AsNoTracking().OrderBy(x => x.MaChuong).ThenBy(x => x.ThuTu).ToListAsync());
    }

    public async Task<IActionResult> Sua(int id = 0)
    {
        var b = id == 0 ? new BaiTap { ThuTu = 1, GioiHanThoiGianMs = 3000, GioiHanBoNhoKB = 262144, KieuSoSanh = "TrimEnd" }
            : await db.BaiTap.AsNoTracking().SingleOrDefaultAsync(x => x.MaBaiTap == id);
        if (b == null) return NotFound();
        return await Form(b, await db.BaiTapNgonNgu.Where(x => x.MaBaiTap == id && x.DangSuDung).Select(x => x.MaNgonNgu).ToArrayAsync());
    }

    private async Task<IActionResult> Form(BaiTap b, int[] ngonNgu, Dictionary<int, string?>? mau = null)
    {
        ViewBag.Chuong = await (from c in db.ChuongHoc
                                join k in db.KhoaHoc on c.MaKhoaHoc equals k.MaKhoaHoc
                                orderby k.TenKhoaHoc, c.ThuTu
                                select new { c.MaChuong, Ten = k.TenKhoaHoc + " - " + c.TenChuong })
            .ToDictionaryAsync(x => x.MaChuong, x => x.Ten);
        ViewBag.NgonNgu = await db.NgonNguLapTrinh.Where(x => x.DangHoatDong).ToListAsync();
        ViewBag.MaMau = mau ?? await db.BaiTapNgonNgu.AsNoTracking()
            .Where(x => x.MaBaiTap == b.MaBaiTap).ToDictionaryAsync(x => x.MaNgonNgu, x => x.MaNguonMau);
        ViewBag.Chon = ngonNgu;
        return View("Sua", b);
    }

    [HttpPost]
    public async Task<IActionResult> Sua([Bind("MaBaiTap,MaChuong,TenBaiTap,DeBai,MoTaDauVao,MoTaDauRa,ThuTu,BatBuoc,HienThi,GioiHanThoiGianMs,GioiHanBoNhoKB,KieuSoSanh,RowVersion")] BaiTap b, int[] ngonNgu, Dictionary<int, string?>? mau)
    {
        ngonNgu ??= Array.Empty<int>();
        mau ??= new();
        if (mau.Values.Any(x => x?.Length > 50000))
            ModelState.AddModelError("", "Mỗi khung code được tối đa 50.000 ký tự.");
        string? LayMau(int id) => mau.TryGetValue(id, out var code) && !string.IsNullOrWhiteSpace(code)
            ? code.ReplaceLineEndings("\n") : null;
        if (b.MaBaiTap != 0 && b.RowVersion is not { Length: 8 }) return BadRequest();
        var c = await db.ChuongHoc.FindAsync(b.MaChuong);
        var ids = await db.NgonNguLapTrinh.Where(x => x.DangHoatDong && ngonNgu.Contains(x.MaNgonNgu)).Select(x => x.MaNgonNgu).ToListAsync();
        if (c == null || ids.Count == 0 || string.IsNullOrWhiteSpace(b.TenBaiTap) || b.TenBaiTap.Length > 150
            || string.IsNullOrWhiteSpace(b.DeBai) || b.ThuTu < 1 || b.MoTaDauVao?.Length > 2000 || b.MoTaDauRa?.Length > 2000
            || b.GioiHanThoiGianMs is < 100 or > 60000 || b.GioiHanBoNhoKB is < 1024 or > 1048576
            || b.KieuSoSanh is not ("TrimEnd" or "Tokens" or "Exact"))
            ModelState.AddModelError("", "Kiểm tra chương, ngôn ngữ, đề bài, thứ tự và giới hạn.");
        if (await db.BaiTap.AnyAsync(x => x.MaChuong == b.MaChuong && x.ThuTu == b.ThuTu && x.MaBaiTap != b.MaBaiTap))
            ModelState.AddModelError("", "Thứ tự này đã có trong chương.");
        if (!ModelState.IsValid) return await Form(b, ngonNgu, mau);

        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable);
            var row = b.MaBaiTap == 0 ? new BaiTap { NgayTao = DateTime.UtcNow } : await db.BaiTap.FindAsync(b.MaBaiTap);
            if (row == null) return NotFound();
            if (b.MaBaiTap != 0)
            {
                if (row.MaChuong != b.MaChuong) return BadRequest();
                db.Entry(row).Property(x => x.RowVersion).OriginalValue = b.RowVersion;
                row.NgayCapNhat = DateTime.UtcNow;
            }
            else db.BaiTap.Add(row);
            if (b.HienThi && await db.TruongHopKiemThu.Where(x => x.MaBaiTap == b.MaBaiTap && x.DangSuDung && !x.LaTestMau).SumAsync(x => x.Diem) != 100)
            {
                ModelState.AddModelError("", "Lưu bản ẩn trước, thêm test chấm đủ 100 điểm rồi mới bật hiển thị.");
                return await Form(b, ngonNgu, mau);
            }
            row.MaChuong = c!.MaChuong;
            row.MaKhoaHoc = c.MaKhoaHoc;
            row.TenBaiTap = b.TenBaiTap.Trim();
            row.DeBai = b.DeBai;
            row.MoTaDauVao = b.MoTaDauVao;
            row.MoTaDauRa = b.MoTaDauRa;
            row.ThuTu = b.ThuTu;
            row.BatBuoc = b.BatBuoc;
            row.HienThi = b.HienThi;
            row.GioiHanThoiGianMs = b.GioiHanThoiGianMs;
            row.GioiHanBoNhoKB = b.GioiHanBoNhoKB;
            row.KieuSoSanh = b.KieuSoSanh;
            await db.SaveChangesAsync();
            var old = await db.BaiTapNgonNgu.Where(x => x.MaBaiTap == row.MaBaiTap).ToListAsync();
            foreach (var item in old)
            {
                item.DangSuDung = ids.Contains(item.MaNgonNgu);
                if (item.DangSuDung && mau.ContainsKey(item.MaNgonNgu))
                    item.MaNguonMau = LayMau(item.MaNgonNgu);
            }
            foreach (var id in ids.Except(old.Select(x => x.MaNgonNgu)))
                db.BaiTapNgonNgu.Add(new() { MaBaiTap = row.MaBaiTap, MaNgonNgu = id, DangSuDung = true, MaNguonMau = LayMau(id) });
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            return RedirectToAction(nameof(Test), new { id = row.MaBaiTap });
        }
        catch (DbUpdateException)
        {
            ModelState.AddModelError("", "Chưa lưu được. Kiểm tra thứ tự hoặc tải lại bản mới nhất.");
            return await Form(b, ngonNgu, mau);
        }
    }

    [HttpGet]
    public async Task<IActionResult> Test(int id)
    {
        var bai = await db.BaiTap.AsNoTracking().SingleOrDefaultAsync(x => x.MaBaiTap == id);
        if (bai == null) return NotFound();
        var ds = await db.TruongHopKiemThu.AsNoTracking().Where(x => x.MaBaiTap == id)
            .OrderBy(x => x.ThuTu).ToListAsync();
        ViewBag.TestXoa = await ChoXoa.Test(db).Where(t => t.MaBaiTap == id).Select(t => t.MaTest).ToListAsync();
        ViewBag.PhienBan = Convert.ToBase64String(bai.RowVersion);
        ViewBag.DanhSach = ds.Select(x => new DongTest
        {
            MaTest = x.MaTest,
            ThuTu = x.ThuTu,
            DauVao = x.DauVao,
            DauRa = x.DauRaMongDoi,
            Mau = x.LaTestMau,
            Dung = x.DangSuDung,
            Diem = x.Diem.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)
        }).ToList();
        return View(bai);
    }

    // Dùng chuỗi để giữ đúng dữ liệu nhập, kể cả khoảng trắng của chế độ Exact.
    public sealed class DongTest
    {
        public int MaTest { get; set; }
        public int ThuTu { get; set; }
        [System.ComponentModel.DataAnnotations.DisplayFormat(ConvertEmptyStringToNull = false)]
        public string DauVao { get; set; } = "";
        [System.ComponentModel.DataAnnotations.DisplayFormat(ConvertEmptyStringToNull = false)]
        public string DauRa { get; set; } = "";
        public bool Mau { get; set; }
        public bool Dung { get; set; }
        public string Diem { get; set; } = "0";
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> LuuTest(int id, string phienBan, List<DongTest> ds, string thaoTac)
    {
        if (!ModelState.IsValid || ds == null || ds.Count == 0 || string.IsNullOrWhiteSpace(phienBan)
            || thaoTac is not ("luu" or "congbo"))
            return BadRequest("Dữ liệu không hợp lệ. Quay lại và kiểm tra các ô đã nhập.");

        var bai = await db.BaiTap.SingleOrDefaultAsync(x => x.MaBaiTap == id);
        if (bai == null) return NotFound();

        IActionResult BaoLoi(string message)
        {
            ModelState.AddModelError("", message);
            ViewBag.DanhSach = ds;
            ViewBag.PhienBan = phienBan;
            return View("Test", bai);
        }

        const string xungDot = "Bài đã thay đổi ở nơi khác. Hãy sao chép phần cần giữ rồi bấm Tải lại.";
        if (phienBan != Convert.ToBase64String(bai.RowVersion)) return BaoLoi(xungDot);
        if (ds.Any(x => x.ThuTu <= 0 || x.MaTest < 0) || ds.Select(x => x.ThuTu).Distinct().Count() != ds.Count)
            return BaoLoi("Thứ tự phải lớn hơn 0 và không trùng nhau, kể cả test đang tắt.");

        var diem = new decimal[ds.Count];
        decimal tong = 0;
        for (int i = 0; i < ds.Count; i++)
        {
            var t = ds[i];
            if (t.Mau) continue;
            if (!decimal.TryParse(t.Diem?.Trim().Replace(',', '.'), System.Globalization.NumberStyles.AllowDecimalPoint,
                System.Globalization.CultureInfo.InvariantCulture, out diem[i])
                || diem[i] <= 0 || diem[i] > 100 || decimal.Round(diem[i], 2) != diem[i])
                return BaoLoi($"Test thứ tự {t.ThuTu} cần từ 0,01 đến 100 điểm, tối đa hai số lẻ.");
            if (t.Dung) tong += diem[i];
        }

        bool hien = bai.HienThi || thaoTac == "congbo";
        if (hien && tong != 100) return BaoLoi($"Tổng hiện là {tong:0.##}. Cần đúng 100 điểm để hiển thị.");
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync();
            // Cập nhật RowVersion của đề trước khi ghi test. EF kiểm tra phiên bản khi UPDATE.
            bai.HienThi = hien;
            bai.NgayCapNhat = DateTime.UtcNow;
            db.Entry(bai).Property(x => x.NgayCapNhat).IsModified = true;
            await db.SaveChangesAsync();

            if (hien && !await db.BaiTapNgonNgu.AnyAsync(x => x.MaBaiTap == id && x.DangSuDung
                && db.NgonNguLapTrinh.Any(n => n.MaNgonNgu == x.MaNgonNgu && n.DangHoatDong)))
                return BaoLoi("Chọn ít nhất một ngôn ngữ đang hoạt động trong Sửa đề bài.");

            var cu = await db.TruongHopKiemThu.Where(x => x.MaBaiTap == id).ToDictionaryAsync(x => x.MaTest);
            var gui = ds.Where(x => x.MaTest != 0).Select(x => x.MaTest).ToList();
            if (gui.Count != cu.Count || !cu.Keys.ToHashSet().SetEquals(gui)) return BaoLoi(xungDot);

            // Dùng vị trí trống tạm thời để đổi chỗ mà không vi phạm UNIQUE(MaBaiTap, ThuTu).
            var daDung = cu.Values.Select(x => x.ThuTu).Concat(ds.Select(x => x.ThuTu)).ToHashSet();
            int tam = 1;
            foreach (var t in ds.Where(x => x.MaTest != 0 && cu[x.MaTest].ThuTu != x.ThuTu))
            {
                while (!daDung.Add(tam)) tam++;
                cu[t.MaTest].ThuTu = tam++;
            }
            await db.SaveChangesAsync();

            for (int i = 0; i < ds.Count; i++)
            {
                var t = ds[i];
                var row = t.MaTest == 0 ? new TruongHopKiemThu { MaBaiTap = id } : cu[t.MaTest];
                if (t.MaTest == 0) db.TruongHopKiemThu.Add(row);
                row.ThuTu = t.ThuTu;
                row.LaTestMau = t.Mau;
                row.DangSuDung = t.Dung;
                row.Diem = diem[i];
                row.DauVao = t.DauVao ?? "";
                row.DauRaMongDoi = t.DauRa ?? "";
            }
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            TempData["Message"] = hien ? "Đã lưu bộ kiểm thử. Bài đang hiển thị." : "Đã lưu bộ kiểm thử. Bài vẫn đang ẩn.";
            return RedirectToAction(nameof(Test), new { id });
        }
        catch (DbUpdateConcurrencyException) { return BaoLoi(xungDot); }
        catch (DbUpdateException) { return BaoLoi("Chưa lưu được bộ kiểm thử. Kiểm tra dữ liệu rồi thử lại."); }
    }
}
