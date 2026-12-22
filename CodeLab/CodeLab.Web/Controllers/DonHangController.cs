using CodeLab.Web.Data;
using CodeLab.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Text.Json;
namespace CodeLab.Web.Controllers;
[Authorize]
public class DonHangController(CodeLabContext db, PaymentService payments, PayOsGateway gateway, ILogger<DonHangController> logger) : Controller
{
    private string U => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    public async Task<IActionResult> Index()
    {
        var now = DateTime.UtcNow;
        var orders = db.DonHang.AsNoTracking().Where(x => x.MaHocVien == U);
        // Chỉ lấy mã các đơn quá hạn còn phải đối soát, không truy vấn từng dòng trong View.
        ViewBag.CanDoiSoat = await orders
            .Where(x => x.TrangThai == "ChoThanhToan" && x.HetHanLuc <= now
                && db.GiaoDichThanhToan.Any(p => p.MaDonHang == x.MaDonHang))
            .Select(x => x.MaDonHang).ToListAsync();
        ViewBag.LucKiemTra = now;
        return View(await orders.OrderByDescending(x => x.NgayTao).ToListAsync());
    }

    public async Task<IActionResult> ChiTiet(long id)
    {
        var row = await db.DonHang.AsNoTracking().FirstOrDefaultAsync(x => x.MaDonHang == id && (x.MaHocVien == U || User.IsInRole("Admin")));
        if (row == null)
            return NotFound();
        ViewBag.Payments = await db.GiaoDichThanhToan.AsNoTracking().Where(x => x.MaDonHang == id).ToListAsync();
        ViewBag.CoQuyen = await db.QuyenHoc.AnyAsync(x => x.MaHocVien == row.MaHocVien && x.MaKhoaHoc == row.MaKhoaHoc);
        ViewBag.CoTheMua = await db.KhoaHoc.AnyAsync(x => x.MaKhoaHoc == row.MaKhoaHoc && x.HienThi && x.MoBan);
        return View(row);
    }
    [HttpPost]
    public async Task<IActionResult> Tao(int courseId)
    {
        try
        {
            var order = await payments.Create(U, courseId);
            return RedirectToAction(nameof(ChiTiet), new
            {
                id = order.MaDonHang
            });
        }
        catch (Exception e) when (e is InvalidOperationException or DbUpdateException) { TempData["Message"] = e is InvalidOperationException ? e.Message : "Đơn hàng vừa thay đổi. Hãy kiểm tra danh sách đơn."; return RedirectToAction(nameof(Index)); }
    }
    [HttpPost]
    public async Task<IActionResult> ThanhToan(long id)
    {
        var row = await db.DonHang.FirstOrDefaultAsync(x => x.MaDonHang == id && x.MaHocVien == U);
        if (row == null)
            return NotFound();
        try
        {
            return Redirect(await payments.Checkout(row));
        }
        catch (Exception e) when (e is InvalidOperationException or HttpRequestException or TaskCanceledException or DbUpdateException) { logger.LogWarning("Checkout failed for order {Id}: {Type}", id, e.GetType().Name); TempData["Message"] = e is InvalidOperationException ? e.Message : "Chưa nhận được phản hồi thanh toán. Kiểm tra trạng thái trước khi thử lại."; return RedirectToAction(nameof(ChiTiet), new { id }); }
    }
    [HttpPost]
    public async Task<IActionResult> KiemTra(long id)
    {
        var row = await db.DonHang.FirstOrDefaultAsync(x => x.MaDonHang == id && (x.MaHocVien == U || User.IsInRole("Admin")));
        if (row == null)
            return NotFound();
        bool laAdmin = User.IsInRole("Admin");
        bool duocKiemTra = laAdmin ? row.TrangThai != "DaThanhToan" : row.TrangThai == "ChoThanhToan";
        if (!duocKiemTra)
        {
            TempData["Message"] = "Trạng thái đơn hàng không cho phép kiểm tra thanh toán.";
            return RedirectToAction(nameof(ChiTiet), new { id });
        }

        var p = await db.GiaoDichThanhToan.FirstOrDefaultAsync(x => x.MaDonHang == id);
        if (p == null)
        {
            TempData["Message"] = "Đơn chưa tạo liên kết thanh toán.";
        }
        else
            try
            {
                await payments.Refresh(p.MaLenhThanhToan);
                TempData["Message"] = row.TrangThai == "ChoThanhToan"
                    ? "Chưa xác nhận được thanh toán. Nếu đã chuyển tiền, vui lòng không chuyển thêm và liên hệ quản trị viên."
                    : "Đã cập nhật trạng thái từ payOS.";
            }
            catch (Exception e) when (e is InvalidOperationException or HttpRequestException or TaskCanceledException or DbUpdateException) { TempData["Message"] = "Chưa đối soát được. Quyền học chỉ cấp sau khi xác minh thành công."; }
        return RedirectToAction(nameof(ChiTiet), new
        {
            id
        });
    }
    [Authorize(Roles = "Admin")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> XuLyKhoiTao(long id, long maLenh, bool daDoiChieu)
    {
        if (!ModelState.IsValid || !daDoiChieu || maLenh <= 0)
            return BadRequest();

        try
        {
            await payments.ResolveUncreated(id, maLenh, U);
            TempData["Message"] = "Đã kiểm tra lại với payOS. Hãy xem trạng thái đơn và lịch sử giao dịch.";
        }
        catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException or TaskCanceledException or DbUpdateException)
        {
            logger.LogWarning("Không thể xử lý đơn {Id}: {Type}", id, ex.GetType().Name);
            TempData["Message"] = "Không thể xác nhận kết quả. Hãy tải lại và đối chiếu với payOS, không thu tiền lần nữa.";
        }
        return RedirectToAction(nameof(ChiTiet), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> Huy(long id)
    {
        var row = await db.DonHang.FirstOrDefaultAsync(x => x.MaDonHang == id && x.MaHocVien == U);
        if (row == null)
            return NotFound();
        try
        {
            await payments.Cancel(row);
        }
        catch (Exception e) when (e is InvalidOperationException or HttpRequestException or TaskCanceledException or DbUpdateException) { TempData["Message"] = "Chưa xác nhận hủy từ payOS. Hãy kiểm tra trạng thái; không chuyển tiền thêm."; }
        return RedirectToAction(nameof(ChiTiet), new
        {
            id
        });
    }
    [AllowAnonymous, HttpPost, IgnoreAntiforgeryToken, RequestSizeLimit(65536)]
    public async Task<IActionResult> Webhook([FromBody] JsonElement body)
    {
        if (!gateway.VerifyWebhook(body, out var code))
            return BadRequest();
        if (!await db.GiaoDichThanhToan.AnyAsync(x => x.MaLenhThanhToan == code))
            return Ok();
        try
        {
            await payments.Refresh(code);
            return Ok();
        }
        catch (Exception e) when (e is InvalidOperationException or HttpRequestException or TaskCanceledException or DbUpdateException) { logger.LogWarning("Webhook reconciliation failed: {Code}", code); return StatusCode(503); }
    }
}
