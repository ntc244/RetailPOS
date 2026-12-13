using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RetailPOS.Domain.Entities;
using System;
using System.Collections.Generic;
using System.Text;

namespace RetailPOS.Infrastructure.Persistence.Configurations
{
    public class UserStoreRoleConfiguration
    : IEntityTypeConfiguration<UserStoreRole>
    {
        public void Configure(
            EntityTypeBuilder<UserStoreRole> builder)
        {
            builder.ToTable("UserStoreRoles");

            // Primary Key
            builder.HasKey(x => x.UserStoreRoleId);

            // Một vai trò không được gán trùng
            // cho cùng người tại cùng cửa hàng
            builder.HasIndex(x => new
            {
                x.UserId,
                x.StoreId,
                x.RoleId
            }).IsUnique();

            // Thời điểm cấp quyền
            builder.Property(x => x.AssignedAt)
                .HasColumnType("datetimeoffset");

            // Quan hệ với Users
            builder.HasOne(x => x.User)
                .WithMany(x => x.UserStoreRoles)
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.NoAction);

            // Quan hệ với Roles
            builder.HasOne(x => x.Role)
                .WithMany(x => x.UserStoreRoles)
                .HasForeignKey(x => x.RoleId)
                .OnDelete(DeleteBehavior.NoAction);

            // Quan hệ với Stores
            builder.HasOne(x => x.Store)
                .WithMany(x => x.UserStoreRoles)
                .HasForeignKey(x => x.StoreId)
                .OnDelete(DeleteBehavior.NoAction);

            // Người thực hiện cấp quyền
            builder.HasOne<User>()
                .WithMany()
                .HasForeignKey(x => x.AssignedByUserId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.NoAction);
        }
    }
}
