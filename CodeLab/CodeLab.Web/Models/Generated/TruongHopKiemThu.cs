namespace CodeLab.Web.Models;
public partial class TruongHopKiemThu
{
    public int MaTest
    {
        get; set;
    }
    public int MaBaiTap
    {
        get; set;
    }
    public string DauVao { get; set; } = "";
    public string DauRaMongDoi { get; set; } = "";
    public bool LaTestMau
    {
        get; set;
    }
    public decimal Diem
    {
        get; set;
    }
    public int ThuTu
    {
        get; set;
    }
    public bool DangSuDung
    {
        get; set;
    }
}
