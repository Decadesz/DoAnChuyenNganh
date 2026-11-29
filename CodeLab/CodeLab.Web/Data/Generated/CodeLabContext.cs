using Microsoft.EntityFrameworkCore;
using CodeLab.Web.Models;
using System.Drawing;
namespace CodeLab.Web.Data;
// Ánh xạ từ script SQL đính kèm; có thể thay bằng Scaffold theo hướng dẫn.
public partial class CodeLabContext(DbContextOptions<CodeLabContext> options) : DbContext(options)
{
    public virtual DbSet<NgonNguLapTrinh> NgonNguLapTrinh { get; set; } = null!;
    public virtual DbSet<KhoaHoc> KhoaHoc { get; set; } = null!;
    public virtual DbSet<ChuongHoc> ChuongHoc { get; set; } = null!;
    public virtual DbSet<BaiGiang> BaiGiang { get; set; } = null!;
    public virtual DbSet<TaiLieu> TaiLieu { get; set; } = null!;
    public virtual DbSet<BaiTap> BaiTap { get; set; } = null!;
    public virtual DbSet<BaiTapNgonNgu> BaiTapNgonNgu { get; set; } = null!;
    public virtual DbSet<TruongHopKiemThu> TruongHopKiemThu { get; set; } = null!;
    public virtual DbSet<DonHang> DonHang { get; set; } = null!;
    public virtual DbSet<GiaoDichThanhToan> GiaoDichThanhToan { get; set; } = null!;
    public virtual DbSet<QuyenHoc> QuyenHoc { get; set; } = null!;
    public virtual DbSet<HoanThanhBaiGiang> HoanThanhBaiGiang { get; set; } = null!;
    public virtual DbSet<BaiNop> BaiNop { get; set; } = null!;
    public virtual DbSet<KetQuaKiemThu> KetQuaKiemThu { get; set; } = null!;
    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<NgonNguLapTrinh>(e =>
        {
            e.ToTable("NgonNguLapTrinh", "dbo");
            e.HasKey(x => new { x.MaNgonNgu });
            e.Property(x => x.MaNgonNgu).HasColumnType("int").IsRequired().ValueGeneratedOnAdd();
            e.Property(x => x.TenNgonNgu).HasColumnType("nvarchar(50)").IsRequired();
            e.Property(x => x.MaJDoodle).HasColumnType("varchar(30)").IsRequired();
            e.Property(x => x.PhienBanJDoodle).HasColumnType("int").IsRequired();
            e.Property(x => x.DangHoatDong).HasColumnType("bit").IsRequired();
        });
        b.Entity<KhoaHoc>(e =>
        {
            e.ToTable("KhoaHoc", "dbo");
            e.HasKey(x => new { x.MaKhoaHoc });
            e.Property(x => x.MaKhoaHoc).HasColumnType("int").IsRequired().ValueGeneratedOnAdd();
            e.Property(x => x.MaNgonNgu).HasColumnType("int").IsRequired();
            e.Property(x => x.TenKhoaHoc).HasColumnType("nvarchar(150)").IsRequired();
            e.Property(x => x.MoTaNgan).HasColumnType("nvarchar(500)").IsRequired();
            e.Property(x => x.MoTaChiTiet).HasColumnType("nvarchar(max)");
            e.Property(x => x.HocPhi).HasColumnType("decimal(18,0)").IsRequired();
            e.Property(x => x.TrinhDo).HasColumnType("nvarchar(30)").IsRequired();
            e.Property(x => x.HinhDaiDien).HasColumnType("nvarchar(500)");
            e.Property(x => x.HienThi).HasColumnType("bit").IsRequired();
            e.Property(x => x.MoBan).HasColumnType("bit").IsRequired();
            e.Property(x => x.NguoiTaoId).HasColumnType("nvarchar(128)");
            e.Property(x => x.NgayTao).HasColumnType("datetime2").IsRequired();
            e.Property(x => x.NgayCapNhat).HasColumnType("datetime2");
            e.Property(x => x.RowVersion).HasColumnType("rowversion").IsRequired().IsRowVersion();
        });
        b.Entity<ChuongHoc>(e =>
        {
            e.ToTable("ChuongHoc", "dbo");
            e.HasKey(x => new { x.MaChuong });
            e.Property(x => x.MaChuong).HasColumnType("int").IsRequired().ValueGeneratedOnAdd();
            e.Property(x => x.MaKhoaHoc).HasColumnType("int").IsRequired();
            e.Property(x => x.TenChuong).HasColumnType("nvarchar(150)").IsRequired();
            e.Property(x => x.ThuTu).HasColumnType("int").IsRequired();
        });
        b.Entity<BaiGiang>(e =>
        {
            e.ToTable("BaiGiang", "dbo");
            e.HasKey(x => new { x.MaBaiGiang });
            e.Property(x => x.MaBaiGiang).HasColumnType("int").IsRequired().ValueGeneratedOnAdd();
            e.Property(x => x.MaChuong).HasColumnType("int").IsRequired();
            e.Property(x => x.MaKhoaHoc).HasColumnType("int").IsRequired();
            e.Property(x => x.TenBaiGiang).HasColumnType("nvarchar(150)").IsRequired();
            e.Property(x => x.NoiDung).HasColumnType("nvarchar(max)").IsRequired();
            e.Property(x => x.DuongDanVideo).HasColumnType("nvarchar(500)");
            e.Property(x => x.HocThu).HasColumnType("bit").IsRequired();
            e.Property(x => x.BatBuoc).HasColumnType("bit").IsRequired();
            e.Property(x => x.HienThi).HasColumnType("bit").IsRequired();
            e.Property(x => x.ThuTu).HasColumnType("int").IsRequired();
            e.Property(x => x.NgayTao).HasColumnType("datetime2").IsRequired();
            e.Property(x => x.NgayCapNhat).HasColumnType("datetime2");
            e.Property(x => x.RowVersion).HasColumnType("rowversion").IsRequired().IsRowVersion();
        });
        b.Entity<TaiLieu>(e =>
        {
            e.ToTable("TaiLieu", "dbo");
            e.HasKey(x => new { x.MaTaiLieu });
            e.Property(x => x.MaTaiLieu).HasColumnType("int").IsRequired().ValueGeneratedOnAdd();
            e.Property(x => x.MaBaiGiang).HasColumnType("int").IsRequired();
            e.Property(x => x.TenTaiLieu).HasColumnType("nvarchar(150)").IsRequired();
            e.Property(x => x.TenTepGoc).HasColumnType("nvarchar(260)").IsRequired();
            e.Property(x => x.DuongDanLuu).HasColumnType("nvarchar(500)").IsRequired();
            e.Property(x => x.LoaiTep).HasColumnType("nvarchar(100)");
            e.Property(x => x.KichThuocBytes).HasColumnType("bigint").IsRequired();
            e.Property(x => x.NgayTaiLen).HasColumnType("datetime2").IsRequired();
        });
        b.Entity<BaiTap>(e =>
        {
            e.ToTable("BaiTap", "dbo");
            e.HasKey(x => new { x.MaBaiTap });
            e.Property(x => x.MaBaiTap).HasColumnType("int").IsRequired().ValueGeneratedOnAdd();
            e.Property(x => x.MaChuong).HasColumnType("int").IsRequired();
            e.Property(x => x.MaKhoaHoc).HasColumnType("int").IsRequired();
            e.Property(x => x.TenBaiTap).HasColumnType("nvarchar(150)").IsRequired();
            e.Property(x => x.DeBai).HasColumnType("nvarchar(max)").IsRequired();
            e.Property(x => x.MoTaDauVao).HasColumnType("nvarchar(2000)");
            e.Property(x => x.MoTaDauRa).HasColumnType("nvarchar(2000)");
            e.Property(x => x.ThuTu).HasColumnType("int").IsRequired();
            e.Property(x => x.BatBuoc).HasColumnType("bit").IsRequired();
            e.Property(x => x.HienThi).HasColumnType("bit").IsRequired();
            e.Property(x => x.GioiHanThoiGianMs).HasColumnType("int").IsRequired();
            e.Property(x => x.GioiHanBoNhoKB).HasColumnType("int").IsRequired();
            e.Property(x => x.KieuSoSanh).HasColumnType("varchar(20)").IsRequired();
            e.Property(x => x.NgayTao).HasColumnType("datetime2").IsRequired();
            e.Property(x => x.NgayCapNhat).HasColumnType("datetime2");
            e.Property(x => x.RowVersion).HasColumnType("rowversion").IsRequired().IsRowVersion();
        });
        b.Entity<BaiTapNgonNgu>(e =>
        {
            e.ToTable("BaiTapNgonNgu", "dbo");
            e.HasKey(x => new { x.MaBaiTap, x.MaNgonNgu });
            e.Property(x => x.MaBaiTap).HasColumnType("int").IsRequired().ValueGeneratedNever();
            e.Property(x => x.MaNgonNgu).HasColumnType("int").IsRequired().ValueGeneratedNever();
            e.Property(x => x.DangSuDung).HasColumnType("bit").IsRequired();
        });
        b.Entity<TruongHopKiemThu>(e =>
        {
            e.ToTable("TruongHopKiemThu", "dbo");
            e.HasKey(x => new { x.MaTest });
            e.Property(x => x.MaTest).HasColumnType("int").IsRequired().ValueGeneratedOnAdd();
            e.Property(x => x.MaBaiTap).HasColumnType("int").IsRequired();
            e.Property(x => x.DauVao).HasColumnType("nvarchar(max)").IsRequired();
            e.Property(x => x.DauRaMongDoi).HasColumnType("nvarchar(max)").IsRequired();
            e.Property(x => x.LaTestMau).HasColumnType("bit").IsRequired();
            e.Property(x => x.Diem).HasColumnType("decimal(5,2)").IsRequired();
            e.Property(x => x.ThuTu).HasColumnType("int").IsRequired();
            e.Property(x => x.DangSuDung).HasColumnType("bit").IsRequired();
        });
        b.Entity<DonHang>(e =>
        {
            e.ToTable("DonHang", "dbo");
            e.HasKey(x => new { x.MaDonHang });
            e.Property(x => x.MaDonHang).HasColumnType("bigint").IsRequired().ValueGeneratedOnAdd();
            e.Property(x => x.MaHocVien).HasColumnType("nvarchar(128)").IsRequired();
            e.Property(x => x.MaKhoaHoc).HasColumnType("int").IsRequired();
            e.Property(x => x.TenKhoaHocLucMua).HasColumnType("nvarchar(150)").IsRequired();
            e.Property(x => x.SoTien).HasColumnType("decimal(18,0)").IsRequired();
            e.Property(x => x.TrangThai).HasColumnType("varchar(20)").IsRequired();
            e.Property(x => x.NgayTao).HasColumnType("datetime2").IsRequired();
            e.Property(x => x.HetHanLuc).HasColumnType("datetime2").IsRequired();
            e.Property(x => x.NgayThanhToan).HasColumnType("datetime2");
            e.Property(x => x.RowVersion).HasColumnType("rowversion").IsRequired().IsRowVersion();
        });
        b.Entity<GiaoDichThanhToan>(e =>
        {
            e.ToTable("GiaoDichThanhToan", "dbo");
            e.HasKey(x => new { x.MaGiaoDich });
            e.Property(x => x.MaGiaoDich).HasColumnType("bigint").IsRequired().ValueGeneratedOnAdd();
            e.Property(x => x.MaDonHang).HasColumnType("bigint").IsRequired();
            e.Property(x => x.MaLenhThanhToan).HasColumnType("bigint").IsRequired();
            e.Property(x => x.MaPaymentLink).HasColumnType("varchar(100)");
            e.Property(x => x.MaThamChieu).HasColumnType("varchar(100)");
            e.Property(x => x.SoTien).HasColumnType("decimal(18,0)").IsRequired();
            e.Property(x => x.TrangThai).HasColumnType("varchar(20)").IsRequired();
            e.Property(x => x.DaXacMinh).HasColumnType("bit").IsRequired();
            e.Property(x => x.PhuongThucXacMinh).HasColumnType("varchar(20)");
            e.Property(x => x.NgayXacMinh).HasColumnType("datetime2");
            e.Property(x => x.MaLoi).HasColumnType("varchar(50)");
            e.Property(x => x.ThongBao).HasColumnType("nvarchar(1000)");
            e.Property(x => x.NgayTao).HasColumnType("datetime2").IsRequired();
            e.Property(x => x.NgayCapNhat).HasColumnType("datetime2");
            e.Property(x => x.ThoiDiemThanhToan).HasColumnType("datetime2");
            e.Property(x => x.RowVersion).HasColumnType("rowversion").IsRequired().IsRowVersion();
        });
        b.Entity<QuyenHoc>(e =>
        {
            e.ToTable("QuyenHoc", "dbo");
            e.HasKey(x => new { x.MaQuyenHoc });
            e.Property(x => x.MaQuyenHoc).HasColumnType("bigint").IsRequired().ValueGeneratedOnAdd();
            e.Property(x => x.MaHocVien).HasColumnType("nvarchar(128)").IsRequired();
            e.Property(x => x.MaKhoaHoc).HasColumnType("int").IsRequired();
            e.Property(x => x.MaDonHang).HasColumnType("bigint").IsRequired();
            e.Property(x => x.NgayCap).HasColumnType("datetime2").IsRequired();
            e.Property(x => x.NguonCap).HasColumnType("varchar(20)").IsRequired();
            e.Property(x => x.NguoiCapId).HasColumnType("nvarchar(128)");
            e.Property(x => x.GhiChu).HasColumnType("nvarchar(1000)");
        });
        b.Entity<HoanThanhBaiGiang>(e =>
        {
            e.ToTable("HoanThanhBaiGiang", "dbo");
            e.HasKey(x => new { x.MaHocVien, x.MaBaiGiang });
            e.Property(x => x.MaHocVien).HasColumnType("nvarchar(128)").IsRequired().ValueGeneratedNever();
            e.Property(x => x.MaBaiGiang).HasColumnType("int").IsRequired().ValueGeneratedNever();
            e.Property(x => x.MaKhoaHoc).HasColumnType("int").IsRequired();
            e.Property(x => x.TruyCapDauLuc).HasColumnType("datetime2").IsRequired();
            e.Property(x => x.TruyCapCuoiLuc).HasColumnType("datetime2").IsRequired();
            e.Property(x => x.DaHoanThanh).HasColumnType("bit").IsRequired();
            e.Property(x => x.HoanThanhLuc).HasColumnType("datetime2");
        });
        b.Entity<BaiNop>(e =>
        {
            e.ToTable("BaiNop", "dbo");
            e.HasKey(x => new { x.MaBaiNop });
            e.Property(x => x.MaBaiNop).HasColumnType("bigint").IsRequired().ValueGeneratedOnAdd();
            e.Property(x => x.MaHocVien).HasColumnType("nvarchar(128)").IsRequired();
            e.Property(x => x.MaKhoaHoc).HasColumnType("int").IsRequired();
            e.Property(x => x.MaBaiTap).HasColumnType("int").IsRequired();
            e.Property(x => x.MaNgonNgu).HasColumnType("int").IsRequired();
            e.Property(x => x.MaNguon).HasColumnType("nvarchar(max)").IsRequired();
            e.Property(x => x.MaJDoodleLucNop).HasColumnType("varchar(30)").IsRequired();
            e.Property(x => x.PhienBanJDoodleLucNop).HasColumnType("int").IsRequired();
            e.Property(x => x.KieuSoSanhLucNop).HasColumnType("varchar(20)").IsRequired();
            e.Property(x => x.GioiHanThoiGianMsLucNop).HasColumnType("int").IsRequired();
            e.Property(x => x.GioiHanBoNhoKBLucNop).HasColumnType("int").IsRequired();
            e.Property(x => x.TrangThai).HasColumnType("varchar(20)").IsRequired();
            e.Property(x => x.Diem).HasColumnType("decimal(5,2)");
            e.Property(x => x.TongTestCham).HasColumnType("int").IsRequired();
            e.Property(x => x.SoTestDat).HasColumnType("int").IsRequired();
            e.Property(x => x.ThoiGianMs).HasColumnType("decimal(18,3)");
            e.Property(x => x.BoNhoKB).HasColumnType("decimal(18,3)");
            e.Property(x => x.ThongBaoLoi).HasColumnType("nvarchar(4000)");
            e.Property(x => x.NgayNop).HasColumnType("datetime2").IsRequired();
            e.Property(x => x.BatDauCham).HasColumnType("datetime2");
            e.Property(x => x.KetThucCham).HasColumnType("datetime2");
            e.Property(x => x.RowVersion).HasColumnType("rowversion").IsRequired().IsRowVersion();
        });
        b.Entity<KetQuaKiemThu>(e =>
        {
            e.ToTable("KetQuaKiemThu", "dbo");
            e.HasKey(x => new { x.MaKetQua });
            e.Property(x => x.MaKetQua).HasColumnType("bigint").IsRequired().ValueGeneratedOnAdd();
            e.Property(x => x.MaBaiNop).HasColumnType("bigint").IsRequired();
            e.Property(x => x.MaTest).HasColumnType("int").IsRequired();
            e.Property(x => x.MaBaiTap).HasColumnType("int").IsRequired();
            e.Property(x => x.ThuTuLucCham).HasColumnType("int").IsRequired();
            e.Property(x => x.DauVaoLucCham).HasColumnType("nvarchar(max)").IsRequired();
            e.Property(x => x.DauRaMongDoiLucCham).HasColumnType("nvarchar(max)").IsRequired();
            e.Property(x => x.DiemToiDaLucCham).HasColumnType("decimal(5,2)").IsRequired();
            e.Property(x => x.DauRaThucTe).HasColumnType("nvarchar(max)");
            e.Property(x => x.TrangThai).HasColumnType("varchar(20)").IsRequired();
            e.Property(x => x.DiemDat).HasColumnType("decimal(5,2)");
            e.Property(x => x.ThoiGianMs).HasColumnType("decimal(18,3)");
            e.Property(x => x.BoNhoKB).HasColumnType("decimal(18,3)");
            e.Property(x => x.ThongBaoLoi).HasColumnType("nvarchar(4000)");
        });
        OnModelCreatingPartial(b);
    }
    partial void OnModelCreatingPartial(ModelBuilder b);
}
