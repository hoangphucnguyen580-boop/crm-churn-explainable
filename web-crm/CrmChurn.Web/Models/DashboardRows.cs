namespace CrmChurn.Web.Models;

// Một khách (vw_KhachDashboard): nguồn là CustomerSnapshots, tức dữ liệu mẫu IBM
public class KhachDashboardRow
{
    public string CustomerId { get; set; } = "";
    public string Contract { get; set; } = "";
    public string InternetService { get; set; } = "";
    public string PaymentMethod { get; set; } = "";
    public int Tenure { get; set; }
    public string NhomTenure { get; set; } = "";     // khóa khớp NhomTenure.DanhSach
    public decimal MonthlyCharges { get; set; }
    public int BacGia { get; set; }                  // 1 thấp, 2 trung, 3 cao (tam phân vị toàn bộ khách)
    public string? ChurnLabel { get; set; }          // NHÃN dữ liệu mẫu, không phải rời bỏ thật
    public decimal? Probability { get; set; }        // dự báo mới nhất; null nếu chưa có
    public string? RiskLevel { get; set; }
}

// Tương tác đã nhóm sẵn (vw_InteractionSummary)
public class InteractionSummaryRow
{
    public DateTime Thang { get; set; }              // ngày đầu tháng
    public string Channel { get; set; } = "";
    public string InteractionType { get; set; } = "";
    public bool IsSimulated { get; set; }
    public int SoTuongTac { get; set; }
}

// Một ticket (vw_TicketDashboard)
public class TicketDashboardRow
{
    public long TicketId { get; set; }
    public string CustomerId { get; set; } = "";
    public string Category { get; set; } = "";
    public string Priority { get; set; } = "";
    public string Status { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public DateTime? ClosedAt { get; set; }
    public decimal? GioXuLy { get; set; }            // chỉ ticket Closed
    public short? SatisfactionScore { get; set; }
    public int? SoNgayTonDong { get; set; }          // chỉ ticket chưa Closed; âm nếu tạo sau ngày mốc
    public bool IsSimulated { get; set; }
}