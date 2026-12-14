using Microsoft.EntityFrameworkCore;
using SmartFashionInventory.Core.Domain;

namespace SmartFashionInventory.Api.Infrastructure;

public sealed partial class InventoryDbContext
{
    private static void ConfigureNotices(ModelBuilder builder)
    {
        builder.Entity<NoticeOutbox>(entry =>
        {
            entry.ToTable("NoticeOutbox", table => table.HasCheckConstraint("CK_NoticeOutbox_Attempts", """
                "Attempts" >= 0 AND ("CompletedAt" IS NULL OR "MaterializedAt" IS NOT NULL)
                """));
            entry.Property(x => x.Action).HasMaxLength(80);
            entry.Property(x => x.Reference).HasMaxLength(160);
            entry.Property(x => x.ErrorCode).HasMaxLength(40);
            entry.HasIndex(x => x.AuditId).IsUnique();
            entry.HasIndex(x => new { x.NextAttemptAt, x.Id }).HasFilter(""" "CompletedAt" IS NULL """);
            entry.HasOne<AuditLog>().WithOne().HasForeignKey<NoticeOutbox>(x => x.AuditId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<Notice>(entry =>
        {
            entry.ToTable("Notifications", table => table.HasCheckConstraint("CK_Notifications_Kind", """
                "Level" BETWEEN 1 AND 5 AND "Audience" BETWEEN 1 AND 9
                """));
            entry.Property(x => x.Kind).HasMaxLength(80);
            entry.Property(x => x.Title).HasMaxLength(160);
            entry.Property(x => x.Body).HasMaxLength(500);
            entry.Property(x => x.Reference).HasMaxLength(160);
            entry.Property(x => x.Path).HasMaxLength(180);
            entry.HasIndex(x => new { x.CreatedAt, x.Id });
            entry.HasIndex(x => new { x.Audience, x.PrimarySite, x.Id });
            entry.HasOne<NoticeOutbox>().WithOne().HasForeignKey<Notice>(x => x.OutboxId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<NoticeRecipient>(entry =>
        {
            entry.ToTable("NotificationRecipients");
            entry.HasKey(x => new { x.NoticeId, x.UserId });
            entry.HasIndex(x => new { x.UserId, x.NoticeId });
            entry.HasIndex(x => new { x.UserId, x.NoticeId }, "IX_NotificationRecipients_Unread")
                .HasFilter(""" "ReadAt" IS NULL """);
            entry.HasOne(x => x.Notice).WithMany().HasForeignKey(x => x.NoticeId).OnDelete(DeleteBehavior.Restrict);
            entry.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
