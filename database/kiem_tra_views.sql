/*==============================================================*/
/* KIỂM 3 VIEW DASHBOARD (chỉ đọc, không sửa dữ liệu nào)       */
/* Chạy SAU views.sql. Cách chạy: mở trong SSMS, ô database     */
/* chọn CRM_Churn, F5. Kết quả: 3 lưới xếp dọc.                 */
/*                                                              */
/* Lưới 1: các mục kiểm, cột KetLuan phải là ĐẠT ở mọi dòng.    */
/* Lưới 2: phân bố mức rủi ro (để xem bằng mắt).                */
/* Lưới 3: số khách và nhãn churn theo nhóm tenure (xem mắt).   */
/*==============================================================*/
USE CRM_Churn;
GO
SET NOCOUNT ON;

-- Lưới 1: các mục kiểm
SELECT Stt, MucKiemTra, ThucTe, DuKien,
       CASE WHEN ThucTe = DuKien THEN N'ĐẠT' ELSE N'SAI' END AS KetLuan
FROM (
    SELECT 1 AS Stt, N'vw_KhachDashboard: số dòng' AS MucKiemTra,
           (SELECT COUNT(*) FROM vw_KhachDashboard) AS ThucTe, 7043 AS DuKien
    UNION ALL SELECT 2, N'vw_KhachDashboard: số khách khác nhau (không đếm trùng)',
           (SELECT COUNT(DISTINCT CustomerID) FROM vw_KhachDashboard), 7043
    UNION ALL SELECT 3, N'ChurnLabel = Yes',
           (SELECT COUNT(*) FROM vw_KhachDashboard WHERE ChurnLabel = 'Yes'), 1869
    UNION ALL SELECT 4, N'ChurnLabel = No',
           (SELECT COUNT(*) FROM vw_KhachDashboard WHERE ChurnLabel = 'No'), 5174
    UNION ALL SELECT 5, N'Tổng 7 nhóm tenure bằng tổng khách',
           (SELECT COUNT(*) FROM vw_KhachDashboard
             WHERE NhomTenure IN ('0-6','7-12','13-24','25-36','37-48','49-60','60+')), 7043
    UNION ALL SELECT 6, N'Khách đủ ba bậc giá 1, 2, 3',
           (SELECT COUNT(*) FROM vw_KhachDashboard WHERE BacGia IN (1,2,3)), 7043
    UNION ALL SELECT 7, N'Ba bậc giá chênh nhau tối đa 1 khách (1 = đạt)',
           (SELECT CASE WHEN MAX(c) - MIN(c) <= 1 THEN 1 ELSE 0 END
              FROM (SELECT COUNT(*) AS c FROM vw_KhachDashboard GROUP BY BacGia) x), 1
    UNION ALL SELECT 8, N'Bậc giá không đảo ngược: mức phí thấp nhất bậc 2 >= cao nhất bậc 1 (1 = đạt)',
           (SELECT CASE WHEN
                (SELECT MIN(MonthlyCharges) FROM vw_KhachDashboard WHERE BacGia = 2)
                >= (SELECT MAX(MonthlyCharges) FROM vw_KhachDashboard WHERE BacGia = 1)
                THEN 1 ELSE 0 END), 1
    UNION ALL SELECT 9, N'RiskLevel ngoài Low, Medium, High (phải là 0)',
           (SELECT COUNT(*) FROM vw_KhachDashboard
             WHERE RiskLevel IS NOT NULL AND RiskLevel NOT IN ('Low','Medium','High')), 0
    UNION ALL SELECT 10, N'Số khách có mức rủi ro trong view bằng số khách IBM có dự báo',
           (SELECT COUNT(*) FROM vw_KhachDashboard WHERE RiskLevel IS NOT NULL),
           (SELECT COUNT(DISTINCT p.CustomerID) FROM ChurnPredictions p
             WHERE p.CustomerID IN (SELECT CustomerID FROM CustomerSnapshots))
    UNION ALL SELECT 11, N'vw_InteractionSummary: tổng bằng số dòng bảng Interactions',
           (SELECT COALESCE(SUM(SoTuongTac), 0) FROM vw_InteractionSummary),
           (SELECT COUNT(*) FROM Interactions)
    UNION ALL SELECT 12, N'vw_TicketDashboard: số dòng bằng số dòng bảng Tickets',
           (SELECT COUNT(*) FROM vw_TicketDashboard), (SELECT COUNT(*) FROM Tickets)
    UNION ALL SELECT 13, N'Ticket Closed có GioXuLy âm hoặc NULL (phải là 0)',
           (SELECT COUNT(*) FROM vw_TicketDashboard
             WHERE Status = 'Closed' AND (GioXuLy IS NULL OR GioXuLy < 0)), 0
    UNION ALL SELECT 14, N'Ticket chưa Closed mà có GioXuLy (phải là 0)',
           (SELECT COUNT(*) FROM vw_TicketDashboard
             WHERE Status <> 'Closed' AND GioXuLy IS NOT NULL), 0
    UNION ALL SELECT 15, N'Ticket Closed mà có SoNgayTonDong (phải là 0)',
           (SELECT COUNT(*) FROM vw_TicketDashboard
             WHERE Status = 'Closed' AND SoNgayTonDong IS NOT NULL), 0
    UNION ALL SELECT 16, N'Kiểu cột BacGia là int (1 = đúng; NTILE mặc định trả bigint làm EF báo lỗi cast)',
           (SELECT CASE WHEN TYPE_NAME(c.system_type_id) = 'int' THEN 1 ELSE 0 END
              FROM sys.columns c
             WHERE c.object_id = OBJECT_ID('dbo.vw_KhachDashboard') AND c.name = 'BacGia'), 1
) AS Kiem
ORDER BY Stt;

-- Lưới 2: phân bố mức rủi ro theo dự báo mới nhất của từng khách
-- (sau khi chạy score_batch.py: khoảng Low 63,7%, Medium 6,8%, High 29,5%;
--  lệch nhẹ nếu đã dự báo lại một số khách trên web)
SELECT COALESCE(RiskLevel, N'Chưa có dự báo') AS MucRuiRo,
       COUNT(*) AS SoKhach,
       CAST(100.0 * COUNT(*) / (SELECT COUNT(*) FROM vw_KhachDashboard) AS decimal(5,1)) AS TyLePhanTram
FROM vw_KhachDashboard
GROUP BY RiskLevel
ORDER BY CASE RiskLevel WHEN 'Low' THEN 1 WHEN 'Medium' THEN 2 WHEN 'High' THEN 3 ELSE 4 END;

-- Lưới 3: số khách và tỷ lệ NHÃN churn (dữ liệu mẫu) theo nhóm tenure
SELECT NhomTenure,
       COUNT(*) AS SoKhach,
       SUM(CASE WHEN ChurnLabel = 'Yes' THEN 1 ELSE 0 END) AS SoNhanChurn,
       CAST(100.0 * SUM(CASE WHEN ChurnLabel = 'Yes' THEN 1 ELSE 0 END) / COUNT(*) AS decimal(5,1)) AS TyLeNhanChurnPhanTram
FROM vw_KhachDashboard
GROUP BY NhomTenure
ORDER BY CASE NhomTenure WHEN '0-6' THEN 1 WHEN '7-12' THEN 2 WHEN '13-24' THEN 3
                         WHEN '25-36' THEN 4 WHEN '37-48' THEN 5 WHEN '49-60' THEN 6 ELSE 7 END;
GO
