namespace CodeLab.Web.ViewModels;

public record MucDieuHuong(int Id, int Chuong, int ThuTuChuong, string Ten);

public record DieuHuongVm(int Khoa, int ViTri, int Tong, MucDieuHuong? Truoc,
    MucDieuHuong? Sau, bool CuoiChuong, int? BaiKhac = null)
{
    // Danh sách đã được lọc theo quyền và sắp theo chương, bài ở controller.
    public static DieuHuongVm? Tao(int khoa, int id, List<MucDieuHuong> ds)
    {
        int i = ds.FindIndex(x => x.Id == id);
        if (i < 0) return null;
        var truoc = i > 0 ? ds[i - 1] : null;
        var sau = i + 1 < ds.Count ? ds[i + 1] : null;
        return new(khoa, i + 1, ds.Count, truoc, sau, sau == null || sau.Chuong != ds[i].Chuong);
    }
}
