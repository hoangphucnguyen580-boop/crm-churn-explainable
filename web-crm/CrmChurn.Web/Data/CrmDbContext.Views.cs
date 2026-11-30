using CrmChurn.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace CrmChurn.Web.Data;

// Phần mở rộng của CrmDbContext (file scaffold KHÔNG sửa tay): khai báo 3 view của dashboard.
// OnModelCreatingPartial là chỗ scaffold chừa sẵn cho việc này.
public partial class CrmDbContext
{
    public virtual DbSet<KhachDashboardRow> KhachDashboards { get; set; }

    public virtual DbSet<InteractionSummaryRow> InteractionSummaries { get; set; }

    public virtual DbSet<TicketDashboardRow> TicketDashboards { get; set; }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder)
    {
        // HasNoKey + ToView: ánh xạ vào view, chỉ đọc, không tạo bảng, không dính ChangeTracker khi AsNoTracking
        modelBuilder.Entity<KhachDashboardRow>(e =>
        {
            e.HasNoKey();
            e.ToView("vw_KhachDashboard");
            e.Property(x => x.CustomerId).HasColumnName("CustomerID");
            e.Property(x => x.MonthlyCharges).HasColumnType("decimal(8, 2)");
            e.Property(x => x.Probability).HasColumnType("decimal(9, 8)");
        });

        modelBuilder.Entity<InteractionSummaryRow>(e =>
        {
            e.HasNoKey();
            e.ToView("vw_InteractionSummary");
            e.Property(x => x.Thang).HasColumnType("date");
        });

        modelBuilder.Entity<TicketDashboardRow>(e =>
        {
            e.HasNoKey();
            e.ToView("vw_TicketDashboard");
            e.Property(x => x.TicketId).HasColumnName("TicketID");
            e.Property(x => x.CustomerId).HasColumnName("CustomerID");
            e.Property(x => x.GioXuLy).HasColumnType("decimal(10, 2)");
        });
    }
}