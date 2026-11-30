namespace CrmChurn.Web.Models;

// Một nhóm tenure: churn và retention proxy
public class TenureRow
{
    public string Khoa { get; set; } = "";
    public string Nhan { get; set; } = "";
    public int SoKhach { get; set; }
    public int SoChurn { get; set; }
    // % nhãn churn của nhóm = số Yes chia số khách (D-05)
    public double TyLeChurn => SoKhach == 0 ? 0 : Math.Round(100.0 * SoChurn / SoKhach, 1);
    // Retention proxy = 1 - churn rate; chỉ là ước lượng từ ảnh chụp một thời điểm
    public double Retention => SoKhach == 0 ? 0 : Math.Round(100.0 * (SoKhach - SoChurn) / SoKhach, 1);
}

public class HopDongPhiRow
{
    public string HopDong { get; set; } = "";
    public int SoKhach { get; set; }
    public decimal PhiTrungBinh { get; set; }       // mức phí hằng tháng (dữ liệu mẫu), KHÔNG phải doanh thu
}

public class PhanKhucRow
{
    public string HopDong { get; set; } = "";
    public string NhomTenureNhan { get; set; } = "";
    public int BacGia { get; set; }
    public string BacGiaNhan => BacGia switch { 1 => "Thấp", 2 => "Trung bình", _ => "Cao" };
    public int SoKhach { get; set; }
    public int SoChurn { get; set; }
    public double TyLeChurn => SoKhach == 0 ? 0 : Math.Round(100.0 * SoChurn / SoKhach, 1);
    public decimal PhiTrungBinh { get; set; }
}

public class RuiRoRow
{
    public string Muc { get; set; } = "";            // Low, Medium, High hoặc None (chưa có dự báo)
    public int SoKhach { get; set; }
    public double TyLe { get; set; }
}

public class KhachCaoRow
{
    public string CustomerId { get; set; } = "";
    public decimal Probability { get; set; }
    public string RiskLevel { get; set; } = "";
}

public class DemRow
{
    public string Ten { get; set; } = "";
    public int So { get; set; }
    public double TyLe { get; set; }
}

public class ThangRow
{
    public string Thang { get; set; } = "";          // MM/yyyy
    public int Tong { get; set; }
    public int Complaint { get; set; }
    public double TyLeComplaint => Tong == 0 ? 0 : Math.Round(100.0 * Complaint / Tong, 1);
}

public class DashboardViewModel
{
    // ----- Bộ lọc đang áp (chỉ cho nhóm Khách hàng và Dự báo) -----
    public string? Contract { get; set; }
    public string? Internet { get; set; }
    public string? Payment { get; set; }
    public string? TenureGroup { get; set; }
    public static readonly string[] CacInternet = { "DSL", "Fiber optic", "No" };

    // ----- Khách hàng (dữ liệu mẫu IBM) -----
    public bool CoKhach => TongKhach > 0;
    public int TongKhach { get; set; }
    public int SoNhanChurn { get; set; }
    public double TyLeNhanChurn => TongKhach == 0 ? 0 : Math.Round(100.0 * SoNhanChurn / TongKhach, 1);
    public decimal? PhiTrungBinh { get; set; }
    public List<TenureRow> Tenure { get; set; } = new();
    public List<HopDongPhiRow> PhiTheoHopDong { get; set; } = new();
    public List<PhanKhucRow> PhanKhuc { get; set; } = new();

    // ----- Dự báo -----
    public List<RuiRoRow> RuiRo { get; set; } = new();
    public List<KhachCaoRow> KhachCao { get; set; } = new();

    // ----- Tương tác (không chịu bộ lọc) -----
    public int TongTuongTac { get; set; }
    public List<DemRow> TheoKenh { get; set; } = new();
    public List<DemRow> TheoLoai { get; set; } = new();
    public List<ThangRow> TheoThang { get; set; } = new();

    // ----- Ticket (không chịu bộ lọc) -----
    public int TongTicket { get; set; }
    public List<DemRow> TicketTheoTrangThai { get; set; } = new();
    public List<DemRow> TicketTheoUuTien { get; set; } = new();
    public decimal? GioXuLyTrungBinh { get; set; }
    public double? HaiLongTrungBinh { get; set; }
    public int TicketQuaHan { get; set; }
    public int NguongQuaHanNgay { get; set; }
}