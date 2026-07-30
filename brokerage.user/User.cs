using brokerage.Contract;
using brokerage.user.DTOs;
using brokerage.user;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace brokerage.user;

public class UserModule : IAppModule
{
    public override string Name => "User & KYC Management";
    public override string TechnicalName => "users";

    public override void ConfigureServices(IServiceCollection services)
    {
        // 🌟 Single service registration for User, Auth & OTP operations
        services.AddScoped<UserService>();
        services.AddScoped<KycVerificationService>();
        ServiceTypeRegistry.Register("UserService", typeof(UserService));
        ServiceTypeRegistry.Register("KycVerificationService", typeof(KycVerificationService));
    }

    public override void ConfigureDbContext(ModelBuilder modelBuilder)
    {
        // 🌟 Registers User Account & KYC mappings into EF Core
        modelBuilder.ConfigureUserAccountEntities();
    }

    public override void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/users").WithTags("Users & Authentication");

        // Register User Endpoint
        group.MapPost("/register", async (RegisterUserRequest req, UserService userService) =>
        {
            var result = await userService.RegisterUserAsync(req);
            return result.Success
                ? Results.Ok(new { result.Message, result.UserId })
                : Results.Conflict(new { result.Message });
        });

        // Verify OTP Endpoint
        group.MapPost("/verify-otp", async (VerifyOtpRequest req, UserService userService) =>
        {
            var result = await userService.VerifyOtpAsync(req);
            return result.Success
                ? Results.Ok(new { result.Message })
                : Results.BadRequest(new { result.Message });
        });

        // Login Endpoint
        group.MapPost("/login", async (LoginRequest req, UserService userService) =>
        {
            var user = await userService.ValidateCredentialsAsync(req.Email, req.Password);
            if (user == null)
                return Results.Unauthorized();

            if (!user.IsActive)
                return Results.Problem("Account is deactivated.", statusCode: StatusCodes.Status403Forbidden);

            return Results.Ok(new { Message = "Login successful", user.Id, user.Email });
        });

        var kycGroup = endpoints.MapGroup("/api/kyc").WithTags("KYC Management");

        kycGroup.MapPost("/submit", async (Guid userId, SubmitKycRequest request, IKycVerificationService kycService) =>
        {
            var result = await kycService.SubmitKycProfileAsync(userId, request);
            return result.Success
                ? Results.Ok(new { result.Message, result.ProfileId })
                : Results.BadRequest(new { result.Message });
        });

        kycGroup.MapGet("/status/{userId:guid}", async (Guid userId, IKycVerificationService kycService) =>
        {
            var status = await kycService.GetKycStatusByUserIdAsync(userId);
            return status != null ? Results.Ok(status) : Results.NotFound();
        });

        kycGroup.MapPost("/review/{profileId:guid}", async (Guid profileId, ReviewKycRequest req, IKycVerificationService kycService) =>
        {
            var result = await kycService.ReviewKycProfileAsync(profileId, req.Approve, req.RejectionReason);
            return result.Success ? Results.Ok(new { result.Message }) : Results.BadRequest(new { result.Message });
        });
    }

    public void RegisterWorkflowSteps(object engine, IServiceProvider serviceProvider)
    {
        // Register KYC verification pipeline steps with ResilientDelegateEngine
    }
}