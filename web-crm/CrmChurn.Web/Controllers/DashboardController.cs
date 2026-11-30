using CrmChurn.Web.Data;
using CrmChurn.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CrmChurn.Web.Controllers;

// Quyền chặn ở máy chủ (R-11): chỉ Manager và Admin xem dashboard; Agent gõ URL sẽ ra trang "Không có quyền"
[Authorize(Roles = "Manager,Admin")]
public class DashboardController : Controller
{
    private readonly CrmDbContext _db;
    private readonly IConfiguration _config;
    private readonly ILogger<DashboardController> _logger;

    public DashboardController(CrmDbContext db, IConfiguration config, ILogger<DashboardController> logger)
    {
        _db = db;
        _config = config;
        _logger = logger;
    }

    // Tỷ lệ phần trăm làm tròn 1 chữ số; mẫu số 0 thì trả 0
    private static double Phan(int tu, int mau) => mau == 0 ? 0 : Math.Round(100.0 * tu / mau, 1);

    [HttpGet]
    public async Task<IActionResult> Index(string? contract, string? internet, string? payment, string? tenureGroup)
    {
        // Chuẩn hóa bộ lọc: giá trị lạ (gõ tay trên URL) thì bỏ, không báo lỗi
        contract = contract != null && CustomerListViewModel.CacHopDong.Contains(contract) ? contract : null;
        internet = internet != null && DashboardViewModel.CacInternet.Contains(internet) ? internet : null;
        payment = payment != null && DanhMucTelco.ThanhToan.Contains(payment) ? payment : null;
        string? nhomKhoa = NhomTenure.DanhSach.FirstOrDefault(n => n.Khoa == tenureGroup).Khoa;

        // Ngưỡng ticket quá hạn: cấu hình được, không hard-code (NFR-10). Giá trị sai thì quay về 30 ngày.
        int nguongQuaHan = _config.GetValue<int>("Dashboard:OverdueDays", 30);
        if (nguongQuaHan < 1) nguongQuaHan = 30;

        try
        {
            var model = new DashboardViewModel
            {
                Contract = contract,
                Internet = internet,
                Payment = payment,
                TenureGroup = nhomKhoa,
                NguongQuaHanNgay = nguongQuaHan
            };

            // ---------------------------------------------------------------
            // Nhóm Khách hàng và Dự báo: cùng một câu truy vấn gốc có áp bộ lọc.
            // EF dịch Where, GroupBy, Count thành SQL trên vw_KhachDashboard,
            // nên việc tính vẫn nằm ở SQL Server.
            // ---------------------------------------------------------------
            IQueryable<KhachDashboardRow> khach = _db.KhachDashboards.AsNoTracking();
            if (contract != null) khach = khach.Where(x => x.Contract == contract);
            if (internet != null) khach = khach.Where(x => x.InternetService == internet);
            if (payment != null) khach = khach.Where(x => x.PaymentMethod == payment);
            if (nhomKhoa != null) khach = khach.Where(x => x.NhomTenure == nhomKhoa);

            // Churn theo nhóm tenure; nhóm không có khách vẫn hiện (số 0) để biểu đồ đủ 7 cột
            var tenureDb = await khach
                .GroupBy(x => x.NhomTenure)
                .Select(g => new { Khoa = g.Key, So = g.Count(), Churn = g.Count(x => x.ChurnLabel == "Yes") })
                .ToListAsync();
            foreach (var nhom in NhomTenure.DanhSach)
            {
                var dong = tenureDb.FirstOrDefault(t => t.Khoa == nhom.Khoa);
                model.Tenure.Add(new TenureRow
                {
                    Khoa = nhom.Khoa,
                    Nhan = nhom.Nhan,
                    SoKhach = dong?.So ?? 0,
                    SoChurn = dong?.Churn ?? 0
                });
            }
            model.TongKhach = model.Tenure.Sum(t => t.SoKhach);
            model.SoNhanChurn = model.Tenure.Sum(t => t.SoChurn);

            // Có khách mới tính tiếp (tránh AVG trên tập rỗng và các truy vấn thừa)
            if (model.CoKhach)
            {
                model.PhiTrungBinh = await khach.AverageAsync(x => (decimal?)x.MonthlyCharges);

                var phiDb = await khach
                    .GroupBy(x => x.Contract)
                    .Select(g => new { HopDong = g.Key, So = g.Count(), Phi = g.Average(x => x.MonthlyCharges) })
                    .ToListAsync();
                model.PhiTheoHopDong = phiDb
                    .OrderBy(p => Array.IndexOf(CustomerListViewModel.CacHopDong, p.HopDong))
                    .Select(p => new HopDongPhiRow { HopDong = p.HopDong, SoKhach = p.So, PhiTrungBinh = Math.Round(p.Phi, 2) })
                    .ToList();

                // Phân khúc: hợp đồng x nhóm tenure x bậc giá (bậc giá đã tính trên TOÀN BỘ khách trong view)
                var khucDb = await khach
                    .GroupBy(x => new { x.Contract, x.NhomTenure, x.BacGia })
                    .Select(g => new
                    {
                        g.Key.Contract,
                        g.Key.NhomTenure,
                        g.Key.BacGia,
                        So = g.Count(),
                        Churn = g.Count(x => x.ChurnLabel == "Yes"),
                        Phi = g.Average(x => x.MonthlyCharges)
                    })
                    .ToListAsync();
                model.PhanKhuc = khucDb
                    .OrderBy(k => Array.IndexOf(CustomerListViewModel.CacHopDong, k.Contract))
                    .ThenBy(k => Array.FindIndex(NhomTenure.DanhSach, n => n.Khoa == k.NhomTenure))
                    .ThenBy(k => k.BacGia)
                    .Select(k => new PhanKhucRow
                    {
                        HopDong = k.Contract,
                        NhomTenureNhan = NhomTenure.DanhSach.First(n => n.Khoa == k.NhomTenure).Nhan,
                        BacGia = k.BacGia,
                        SoKhach = k.So,
                        SoChurn = k.Churn,
                        PhiTrungBinh = Math.Round(k.Phi, 2)
                    })
                    .ToList();

                // Dự báo: phân bố mức rủi ro (mức LƯU lúc dự báo) và 10 khách điểm cao nhất
                var ruiRoDb = await khach
                    .GroupBy(x => x.RiskLevel)
                    .Select(g => new { Muc = g.Key, So = g.Count() })
                    .ToListAsync();
                foreach (string muc in new[] { "Low", "Medium", "High", "None" })
                {
                    int so = ruiRoDb.Where(r => (r.Muc ?? "None") == muc).Sum(r => r.So);
                    model.RuiRo.Add(new RuiRoRow { Muc = muc, SoKhach = so, TyLe = Phan(so, model.TongKhach) });
                }

                model.KhachCao = await khach
                    .Where(x => x.Probability != null)
                    .OrderByDescending(x => x.Probability)
                    .ThenBy(x => x.CustomerId)
                    .Take(10)
                    .Select(x => new KhachCaoRow
                    {
                        CustomerId = x.CustomerId,
                        Probability = x.Probability ?? 0,
                        RiskLevel = x.RiskLevel ?? ""
                    })
                    .ToListAsync();
            }

            // ---------------------------------------------------------------
            // Nhóm Tương tác (KHÔNG chịu bộ lọc): view đã nhóm sẵn, vài trăm dòng
            // ---------------------------------------------------------------
            var tuongTac = await _db.InteractionSummaries.AsNoTracking().ToListAsync();
            model.TongTuongTac = tuongTac.Sum(t => t.SoTuongTac);
            model.TheoKenh = DanhMucTuongTac.Kenh
                .Select(k => { int so = tuongTac.Where(t => t.Channel == k).Sum(t => t.SoTuongTac); return new DemRow { Ten = k, So = so, TyLe = Phan(so, model.TongTuongTac) }; })
                .ToList();
            model.TheoLoai = DanhMucTuongTac.Loai
                .Select(l => { int so = tuongTac.Where(t => t.InteractionType == l).Sum(t => t.SoTuongTac); return new DemRow { Ten = l, So = so, TyLe = Phan(so, model.TongTuongTac) }; })
                .ToList();
            model.TheoThang = tuongTac
                .GroupBy(t => t.Thang)
                .OrderBy(g => g.Key)
                .Select(g => new ThangRow
                {
                    Thang = g.Key.ToString("MM/yyyy"),
                    Tong = g.Sum(t => t.SoTuongTac),
                    Complaint = g.Where(t => t.InteractionType == "Complaint").Sum(t => t.SoTuongTac)
                })
                .ToList();

            // ---------------------------------------------------------------
            // Nhóm Ticket (KHÔNG chịu bộ lọc)
            // ---------------------------------------------------------------
            IQueryable<TicketDashboardRow> ticket = _db.TicketDashboards.AsNoTracking();
            model.TongTicket = await ticket.CountAsync();

            var theoTrangThai = await ticket.GroupBy(t => t.Status)
                .Select(g => new { Ten = g.Key, So = g.Count() }).ToListAsync();
            model.TicketTheoTrangThai = DanhMucTicket.TrangThai
                .Select(s => { int so = theoTrangThai.Where(x => x.Ten == s).Sum(x => x.So); return new DemRow { Ten = s, So = so, TyLe = Phan(so, model.TongTicket) }; })
                .ToList();

            var theoUuTien = await ticket.GroupBy(t => t.Priority)
                .Select(g => new { Ten = g.Key, So = g.Count() }).ToListAsync();
            model.TicketTheoUuTien = DanhMucTicket.UuTien
                .Select(u => { int so = theoUuTien.Where(x => x.Ten == u).Sum(x => x.So); return new DemRow { Ten = u, So = so, TyLe = Phan(so, model.TongTicket) }; })
                .ToList();

            // Thời gian xử lý TB = TB(ClosedAt - CreatedAt) của ticket Closed (FR-27); AVG bỏ qua NULL
            model.GioXuLyTrungBinh = await ticket.AverageAsync(t => t.GioXuLy);
            model.HaiLongTrungBinh = await ticket.AverageAsync(t => (double?)t.SatisfactionScore);

            // Quá hạn: chưa Closed và tồn đọng quá N ngày tính từ ngày mốc SnapshotDate (đã chốt 23/11/2026).
            // Ticket tạo sau ngày mốc có số ngày âm nên không bao giờ bị tính quá hạn.
            model.TicketQuaHan = await ticket.CountAsync(t => t.Status != "Closed" && t.SoNgayTonDong > nguongQuaHan);

            return View(model);
        }
        catch (Exception ex)
        {
            // Không hiện số rỗng giả khi mất kết nối: báo lỗi rõ ràng, ghi log kỹ thuật (UC-06, ngoại lệ 2b)
            _logger.LogError(ex, "Lỗi khi tải dashboard");
            return View("LoiHeThong");
        }
    }
}