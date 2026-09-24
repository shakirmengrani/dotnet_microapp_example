using brokerage.Contract;
using brokerage.resilientengine.Engine;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace brokerage.user;

// ==========================================
// 1. MODULE CONTRACT (Loaded by core host)
// ==========================================
public class UserModule : IAppModule
{
    public override string Name => "User Management Module";
    public override string TechnicalName => "user_management";

    public override void ConfigureServices(IServiceCollection services)
    {
        services.AddScoped<IUserService, UserService>();
    }

    public override void ConfigureDbContext(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<UserAccount>(entity =>
        {
            entity.ToTable("Users", "user_module");
            entity.HasKey(u => u.Id);
            entity.HasIndex(u => u.Email).IsUnique();
            entity.Property(u => u.Email).IsRequired().HasMaxLength(256);
            entity.Property(u => u.PasswordHash).IsRequired();
            
            // Store Enum as String in Postgres for DB readability
            entity.Property(u => u.Role)
                  .HasConversion<string>()
                  .IsRequired();
        });
    }

    public override void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/user").WithTags("User Authentication & Profile");

        group.MapPost("/register", async (RegisterUserRequest request, IUserService userService, CancellationToken ct) =>
        {
            var result = await userService.RegisterAsync(request, ct);
            return Results.Ok(result);
        });

        group.MapPost("/login", async (LoginUserRequest request, IUserService userService, CancellationToken ct) =>
        {
            var result = await userService.LoginAsync(request, ct);
            return Results.Ok(result);
        });

        group.MapPost("/verify", async (VerifyUserRequest request, HttpContext context, IUserService userService, CancellationToken ct) =>
        {
            var userIdClaim = context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userIdClaim) || !Guid.TryParse(userIdClaim, out var userId))
            {
                return Results.Unauthorized();
            }

            var result = await userService.VerifyAsync(userId, request, ct);
            return Results.Ok(result);
        }).RequireAuthorization();
    }

    public override void RegisterWorkflowSteps(ResilientDelegateEngine engine, IServiceProvider serviceProvider)
    {
        // Register workflow steps if needed
    }
}

// ==========================================
// 2. DOMAIN ENTITY
// ==========================================
public class UserAccount
{
    public Guid Id { get; private set; } = Guid.NewGuid();
    public string Email { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public string FirstName { get; private set; } = string.Empty;
    public string LastName { get; private set; } = string.Empty;
    public UserRole Role { get; private set; } = UserRole.Retailer;
    
    // Verification State
    public bool IsVerified { get; private set; } = false;
    public string? VerificationCode { get; private set; }
    public DateTime? VerificationCodeExpiresAt { get; private set; }
    
    public DateTime CreatedAt { get; private set; } = DateTime.UtcNow;

    private UserAccount() { } // Required by EF Core

    public static UserAccount CreateUnverified(
        string email, 
        string passwordHash, 
        string firstName, 
        string lastName, 
        UserRole role, 
        string code)
    {
        return new UserAccount
        {
            Email = email.ToLowerInvariant().Trim(),
            PasswordHash = passwordHash,
            FirstName = firstName,
            LastName = lastName,
            Role = role,
            IsVerified = false,
            VerificationCode = code,
            VerificationCodeExpiresAt = DateTime.UtcNow.AddDays(7)
        };
    }

    public bool Verify(string code)
    {
        if (IsVerified) return true;
        if (VerificationCode != code || DateTime.UtcNow > VerificationCodeExpiresAt)
        {
            return false;
        }

        IsVerified = true;
        VerificationCode = null;
        VerificationCodeExpiresAt = null;
        return true;
    }
}