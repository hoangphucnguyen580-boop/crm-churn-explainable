/*==============================================================*/
/* VIEW CHO DASHBOARD (đề tài 18, Mức 1, P6, UC-06)             */
/*                                                              */
/* 3 view, chỉ ĐỌC, không sửa dữ liệu nào:                      */
/*   1. vw_KhachDashboard    : mỗi khách MỘT dòng (nhóm Khách   */
/*                             hàng và Dự báo, chịu bộ lọc)     */
/*   2. vw_InteractionSummary: tương tác đã nhóm sẵn            */
/*   3. vw_TicketDashboard   : mỗi ticket MỘT dòng              */
/*                                                              */
/* Lệch kế hoạch Mục 7.5 (6 view): bộ lọc phải áp TRƯỚC khi     */
/* nhóm, nên dùng một view gốc cho khách thay vì 4 view lặp     */
/* lại cùng logic lọc. Ghi vào Mục 14 của kế hoạch.             */
/*                                                              */
/* Cách chạy: mở trong SSMS, ô database chọn CRM_Churn, F5.     */
/* Chạy lại nhiều lần được (CREATE OR ALTER).                   */
/*==============================================================*/
USE CRM_Churn;
GO

/*--------------------------------------------------------------*/
/* 1. vw_KhachDashboard                                         */
/*                                                              */
/* - Nguồn: CustomerSnapshots (dữ liệu mẫu IBM), KHÔNG dùng     */
/*   CustomerContracts, vì nhãn dashboard ghi "dữ liệu mẫu IBM" */
/*   và snapshot không bị web sửa (BR-05).                      */
/* - Mỗi khách lấy snapshot MỚI NHẤT, để sau này có thêm        */
/*   snapshot cũng không đếm trùng khách.                       */
/* - NhomTenure: khóa khớp NhomTenure.DanhSach trong C#         */
/*   ('0-6', '7-12', '13-24', '25-36', '37-48', '49-60', '60+').*/
/* - BacGia: tam phân vị MonthlyCharges tính trên TOÀN BỘ khách */
/*   (1 = thấp, 2 = trung, 3 = cao). Hàm cửa sổ chạy trước khi  */
/*   bộ lọc của web được áp, nên ranh giới bậc không nhảy khi   */
/*   lọc. Cùng mức phí thì xếp theo CustomerID cho kết quả cố   */
/*   định.                                                      */
/* - RiskLevel, Probability: dự báo MỚI NHẤT của khách (kể cả   */
/*   dòng do web ghi); NULL nếu khách chưa có dự báo.           */
/* - ChurnLabel là NHÃN DỮ LIỆU MẪU, không phải rời bỏ thật.    */
/*--------------------------------------------------------------*/
CREATE OR ALTER VIEW dbo.vw_KhachDashboard
AS
WITH SnapshotMoiNhat AS (
    SELECT s.CustomerID, s.Contract, s.InternetService, s.PaymentMethod,
           s.Tenure, s.MonthlyCharges, s.ChurnLabel,
           ROW_NUMBER() OVER (PARTITION BY s.CustomerID
                              ORDER BY s.SnapshotDate DESC, s.SnapshotID DESC) AS Rn
    FROM dbo.CustomerSnapshots s
),
DuBaoMoiNhat AS (
    SELECT p.CustomerID, p.Probability, p.RiskLevel,
           ROW_NUMBER() OVER (PARTITION BY p.CustomerID
                              ORDER BY p.PredictionTime DESC, p.PredictionID DESC) AS Rn
    FROM dbo.ChurnPredictions p
    WHERE p.CustomerID IS NOT NULL            -- bỏ dòng nhập thủ công
),
Goc AS (
    SELECT m.CustomerID, m.Contract, m.InternetService, m.PaymentMethod,
           m.Tenure,
           CASE WHEN m.Tenure <= 6  THEN '0-6'
                WHEN m.Tenure <= 12 THEN '7-12'
                WHEN m.Tenure <= 24 THEN '13-24'
                WHEN m.Tenure <= 36 THEN '25-36'
                WHEN m.Tenure <= 48 THEN '37-48'
                WHEN m.Tenure <= 60 THEN '49-60'
                ELSE '60+' END AS NhomTenure,
           m.MonthlyCharges,
           -- NTILE trả về bigint; ép về int để khớp kiểu int của KhachDashboardRow.BacGia (nếu không EF báo InvalidCastException)
           CAST(NTILE(3) OVER (ORDER BY m.MonthlyCharges, m.CustomerID) AS int) AS BacGia,
           m.ChurnLabel
    FROM SnapshotMoiNhat m
    WHERE m.Rn = 1
)
SELECT g.CustomerID, g.Contract, g.InternetService, g.PaymentMethod,
       g.Tenure, g.NhomTenure, g.MonthlyCharges, g.BacGia, g.ChurnLabel,
       d.Probability, d.RiskLevel
FROM Goc g
LEFT JOIN DuBaoMoiNhat d ON d.CustomerID = g.CustomerID AND d.Rn = 1;
GO

/*--------------------------------------------------------------*/
/* 2. vw_InteractionSummary                                     */
/*                                                              */
/* Tương tác đã nhóm theo (tháng, kênh, loại, mô phỏng).        */
/* Web cộng tiếp theo chiều cần xem: theo kênh, theo loại,      */
/* theo tháng; tỷ lệ Complaint = số dòng loại 'Complaint' chia  */
/* tổng. KHÔNG chịu bộ lọc của dashboard (tương tác không có    */
/* hợp đồng hay tenure để lọc).                                 */
/*--------------------------------------------------------------*/
CREATE OR ALTER VIEW dbo.vw_InteractionSummary
AS
SELECT DATEFROMPARTS(YEAR(i.InteractionDate), MONTH(i.InteractionDate), 1) AS Thang,
       i.Channel,
       i.InteractionType,
       i.IsSimulated,
       COUNT(*) AS SoTuongTac
FROM dbo.Interactions i
GROUP BY DATEFROMPARTS(YEAR(i.InteractionDate), MONTH(i.InteractionDate), 1),
         i.Channel, i.InteractionType, i.IsSimulated;
GO

/*--------------------------------------------------------------*/
/* 3. vw_TicketDashboard                                        */
/*                                                              */
/* Mỗi ticket một dòng:                                         */
/* - GioXuLy       = (ClosedAt - CreatedAt) tính bằng giờ, chỉ  */
/*                   ticket Closed (FR-27); chưa đóng thì NULL. */
/* - SoNgayTonDong = số ngày từ lúc tạo đến NGÀY MỐC (snapshot  */
/*                   mới nhất), chỉ ticket chưa Closed. Ngưỡng  */
/*                   quá hạn N (mặc định 30 ngày) nằm ở         */
/*                   appsettings.json nên web so sánh, view     */
/*                   không đóng cứng. Ticket tạo SAU ngày mốc   */
/*                   (do web ghi) có số âm: không bao giờ bị    */
/*                   tính quá hạn.                              */
/*--------------------------------------------------------------*/
CREATE OR ALTER VIEW dbo.vw_TicketDashboard
AS
SELECT t.TicketID, t.CustomerID, t.Category, t.Priority, t.Status,
       t.CreatedAt, t.ClosedAt,
       CASE WHEN t.Status = 'Closed'
            THEN CAST(DATEDIFF(MINUTE, t.CreatedAt, t.ClosedAt) / 60.0 AS decimal(10,2))
       END AS GioXuLy,
       t.SatisfactionScore,
       CASE WHEN t.Status <> 'Closed'
            THEN DATEDIFF(DAY, t.CreatedAt, moc.NgayMoc)
       END AS SoNgayTonDong,
       t.IsSimulated
FROM dbo.Tickets t
CROSS JOIN (SELECT MAX(SnapshotDate) AS NgayMoc FROM dbo.CustomerSnapshots) moc;
GO

PRINT N'Đã tạo hoặc cập nhật 3 view dashboard.';
GO
