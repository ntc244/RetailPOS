using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RetailPOS.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace RetailPOS.Infrastructure.Persistence.Configurations
{
    public class AuditLogConfiguration
    : IEntityTypeConfiguration<AuditLog>
    {
        public void Configure(EntityTypeBuilder<AuditLog> builder)
        {
            builder.ToTable("AuditLogs", table =>
            {
                // Chỉ chấp nhận dữ liệu JSON hợp lệ
                table.HasCheckConstraint(
                    "CK_AuditLogs_DetailsJson",
                    "ISJSON([DetailsJson]) = 1");
            });

            // Primary Key
            builder.HasKey(x => x.AuditLogId);

            // Loại hành động
            builder.Property(x => x.ActionCode)
                .IsRequired()
                .HasMaxLength(80);

            // Loại đối tượng bị tác động
            builder.Property(x => x.EntityType)
                .IsRequired()
                .HasMaxLength(80);

            // ID của đối tượng bị tác động
            builder.Property(x => x.EntityId)
                .IsRequired()
                .HasMaxLength(100);

            // Kết quả hành động
            builder.Property(x => x.Outcome)
                .IsRequired()
                .HasMaxLength(30);

            // Thông tin chi tiết
            builder.Property(x => x.DetailsJson)
                .IsRequired()
                .HasColumnType("nvarchar(max)")
                .HasDefaultValue("{}");

            // Mã truy vết yêu cầu
            builder.Property(x => x.RequestId)
                .IsRequired()
                .HasMaxLength(100);

            // Thời điểm xảy ra
            builder.Property(x => x.OccurredAt)
                .HasColumnType("datetimeoffset");

            // Index tìm nhật ký theo cửa hàng
            builder.HasIndex(x => new
            {
                x.StoreId,
                x.OccurredAt
            });

            // Index tìm nhật ký theo nhân viên
            builder.HasIndex(x => new
            {
                x.ActorUserId,
                x.OccurredAt
            });

            // Index tìm lịch sử của một đối tượng
            builder.HasIndex(x => new
            {
                x.EntityType,
                x.EntityId,
                x.OccurredAt
            });

            // Index truy vết theo RequestId
            builder.HasIndex(x => x.RequestId);

            // Quan hệ với Stores (FK cho phép NULL)
            builder.HasOne(x => x.Store)
                .WithMany(x => x.AuditLogs)
                .HasForeignKey(x => x.StoreId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.ClientNoAction);

            // Quan hệ với Users (FK cho phép NULL)
            builder.HasOne(x => x.ActorUser)
                .WithMany(x => x.AuditLogs)
                .HasForeignKey(x => x.ActorUserId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.ClientNoAction);
        }
    }
}
