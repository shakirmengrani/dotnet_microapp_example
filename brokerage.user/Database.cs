using brokerage.user.Models;
using Microsoft.EntityFrameworkCore;

namespace brokerage.user;

public static class UserAccountEntityConfiguration
{
    public static void ConfigureUserAccountEntities(this ModelBuilder modelBuilder)
    {
      Console.WriteLine("Configuring User Account Entities...");       
        // ==========================================
        // 1. User Account Entity Mapping
        // ==========================================
        modelBuilder.Entity<UserAccount>(entity =>
        {
            entity.ToTable("users");
            entity.HasKey(u => u.Id);

            entity.Property(u => u.Email)
                  .HasMaxLength(255)
                  .IsRequired();

            entity.Property(u => u.Phone)
                  .HasMaxLength(30)
                  .IsRequired();

            entity.Property(u => u.PasswordHash)
                  .HasMaxLength(500)
                  .IsRequired();

            entity.Property(u => u.IsEmailVerified)
                  .HasDefaultValue(false);

            entity.Property(u => u.IsPhoneVerified)
                  .HasDefaultValue(false);

            entity.Property(u => u.IsTwoFactorEnabled)
                  .HasDefaultValue(false);

            entity.Property(u => u.IsActive)
                  .HasDefaultValue(true);

            entity.Property(u => u.CreatedAt)
                  .IsRequired();

            // Indexes
            entity.HasIndex(u => u.Email).IsUnique();
            entity.HasIndex(u => u.Phone).IsUnique();

            // 1-to-1 Relationship with UserKycProfile
            entity.HasOne(u => u.KycProfile)
                  .WithOne(k => k.User)
                  .HasForeignKey<UserKycProfile>(k => k.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // ==========================================
        // 2. User OTP Entity Mapping
        // ==========================================
        modelBuilder.Entity<UserOtp>(entity =>
        {
            entity.ToTable("user_otps");
            entity.HasKey(o => o.Id);

            entity.Property(o => o.CodeHash)
                  .HasMaxLength(255)
                  .IsRequired();

            entity.Property(o => o.Destination)
                  .HasMaxLength(255)
                  .IsRequired();

            entity.Property(o => o.Type)
                  .HasConversion<string>()
                  .HasMaxLength(30)
                  .IsRequired();

            entity.Property(o => o.IsUsed)
                  .HasDefaultValue(false);

            entity.Property(o => o.AttemptCount)
                  .HasDefaultValue(0);

            entity.Property(o => o.ExpiresAt)
                  .IsRequired();

            entity.Property(o => o.CreatedAt)
                  .IsRequired();

            entity.HasIndex(o => new { o.UserId, o.Destination, o.IsUsed, o.ExpiresAt });

            entity.HasOne(o => o.User)
                  .WithMany(u => u.Otps)
                  .HasForeignKey(o => o.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // ==========================================
        // 3. User KYC Profile Entity Mapping
        // ==========================================
        modelBuilder.Entity<UserKycProfile>(entity =>
        {
            entity.ToTable("user_kyc_profiles");
            entity.HasKey(k => k.Id);

            entity.Property(k => k.FirstName)
                  .HasMaxLength(100)
                  .IsRequired();

            entity.Property(k => k.LastName)
                  .HasMaxLength(100)
                  .IsRequired();

            entity.Property(k => k.DateOfBirth)
                  .IsRequired();

            entity.Property(k => k.Nationality)
                  .HasMaxLength(3) // ISO 3166-1 alpha-3 code (e.g., USA, GBR)
                  .IsRequired();

            entity.Property(k => k.TaxIdNumber)
                  .HasMaxLength(50);

            entity.Property(k => k.Status)
                  .HasConversion<int>()
                  .HasDefaultValue(KycStatus.Pending);

            entity.Property(k => k.RejectionReason)
                  .HasMaxLength(500);

            entity.Property(k => k.SubmittedAt);
            entity.Property(k => k.VerifiedAt);

            // Fast lookup index for KYC status queries
            entity.HasIndex(k => k.Status);
            entity.HasIndex(k => k.UserId).IsUnique();
        });

        // ==========================================
        // 4. User KYC Document Entity Mapping
        // ==========================================
        modelBuilder.Entity<UserKycDocument>(entity =>
        {
            entity.ToTable("user_kyc_documents");
            entity.HasKey(d => d.Id);

            entity.Property(d => d.DocumentType)
                  .HasConversion<string>()
                  .HasMaxLength(50)
                  .IsRequired();

            entity.Property(d => d.DocumentNumber)
                  .HasMaxLength(100);

            entity.Property(d => d.FileUrl)
                  .HasMaxLength(1000)
                  .IsRequired();

            entity.Property(d => d.VerificationStatus)
                  .HasConversion<int>()
                  .HasMaxLength(30)
                  .HasDefaultValue(KycStatus.Pending);

            entity.Property(d => d.UploadedAt)
                  .IsRequired();

            // 1-to-Many Relationship: KycProfile -> KycDocuments
            entity.HasOne(d => d.KycProfile)
                  .WithMany(k => k.Documents)
                  .HasForeignKey(d => d.KycProfileId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // ==========================================
        // 5. User Address Entity Mapping (KYC Address)
        // ==========================================
        modelBuilder.Entity<UserAddress>(entity =>
        {
            entity.ToTable("user_addresses");
            entity.HasKey(a => a.Id);

            entity.Property(a => a.StreetLine1)
                  .HasMaxLength(255)
                  .IsRequired();

            entity.Property(a => a.StreetLine2)
                  .HasMaxLength(255);

            entity.Property(a => a.City)
                  .HasMaxLength(100)
                  .IsRequired();

            entity.Property(a => a.State)
                  .HasMaxLength(100);

            entity.Property(a => a.PostalCode)
                  .HasMaxLength(20)
                  .IsRequired();

            entity.Property(a => a.Country)
                  .HasMaxLength(3) // ISO 3166-1 alpha-3
                  .IsRequired();

            entity.Property(a => a.IsPrimary)
                  .HasDefaultValue(true);

            // 1-to-Many Relationship: KycProfile -> Addresses
            entity.HasOne(a => a.KycProfile)
                  .WithMany(k => k.Addresses)
                  .HasForeignKey(a => a.KycProfileId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Role>(builder =>
        {
              // Primary Key
            builder.HasKey(r => r.Id);

            // Column Constraints
            builder.Property(r => r.Name)
                  .IsRequired()
                  .HasMaxLength(50);

            builder.Property(r => r.Description)
                  .HasMaxLength(250);

            // Unique Index (Prevents duplicate role names)
            builder.HasIndex(r => r.Name)
                  .IsUnique();
        });

        modelBuilder.Entity<UserRole>(builder =>
        {
            builder.HasKey(ur => new { ur.UserId, ur.RoleId });

            builder.HasOne(ur => ur.User)
                  .WithMany(u => u.UserRoles)
                  .HasForeignKey(ur => ur.UserId)
                  .OnDelete(DeleteBehavior.Cascade);

            builder.HasOne(ur => ur.Role)
                  .WithMany(r => r.UserRoles)
                  .HasForeignKey(ur => ur.RoleId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

    }
}