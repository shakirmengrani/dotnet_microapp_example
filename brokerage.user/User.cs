using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;
using brokerage.Contract;
using brokerage.user.DTOs;
using brokerage.user.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Authorization;

namespace brokerage.user;

public class UserModule : IAppModule
{
    public override string Name => "User & KYC Management";
    public override string TechnicalName => "users";

    public override void ConfigureServices(IServiceCollection services)
    {
        // 🌟 Service Registrations
        services.AddScoped<IJwtTokenService, JwtTokenService>();

        // Register Flat File Store as a Singleton for fast, in-memory lookups
        services.AddSingleton<PermissionStore>();

        // Register Dynamic Policy Provider & Authorization Handler
        services.AddSingleton<IAuthorizationPolicyProvider, DynamicPolicyProvider>();
        services.AddScoped<IAuthorizationHandler, PermissionHandler>();

        services.AddScoped<UserService>();
        services.AddScoped<IKycVerificationService, KycVerificationService>();

        ServiceTypeRegistry.Register("UserService", typeof(UserService));
        ServiceTypeRegistry.Register("KycVerificationService", typeof(KycVerificationService));
    }

    public override void ConfigureDbContext(ModelBuilder modelBuilder)
    {
        modelBuilder.ConfigureUserAccountEntities();
    }

    public override void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        var userGroup = endpoints.MapGroup("/api/users").WithTags("Users & Authentication");

        // Public Authentication Endpoints
        userGroup.MapPost("/register", async (RegisterUserRequest req, UserService userService) =>
        {
            var result = await userService.RegisterUserAsync(req);
            return result.Success
                ? Results.Ok(new { result.Message, result.UserId })
                : Results.Conflict(new { result.Message });
        });

        userGroup.MapPost("/verify-otp", async (VerifyOtpRequest req, UserService userService) =>
        {
            var result = await userService.VerifyOtpAsync(req);
            return result.Success
                ? Results.Ok(new { result.Message })
                : Results.BadRequest(new { result.Message });
        });

        userGroup.MapPost("/login", async (LoginRequest req, UserService userService) =>
        {
            var (success, response, message) = await userService.LoginAsync(req);
            return success ? Results.Ok(response) : Results.Unauthorized();
        });

        // 🔒 Protected Authenticated User Route
        userGroup.MapGet("/me", (ClaimsPrincipal claims) =>
        {
            var userId = claims.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
            var email = claims.FindFirst(JwtRegisteredClaimNames.Email)?.Value;
            var kycStatus = claims.FindFirst("kyc_status")?.Value;

            return Results.Ok(new { UserId = userId, Email = email, KycStatus = kycStatus });
        }).RequireAuthorization();

        // KYC Management Endpoints
        var kycGroup = endpoints.MapGroup("/api/kyc").WithTags("KYC Management");

        // 🔒 Submit KYC Profile (Authenticated)
        kycGroup.MapPost("/submit", async (ClaimsPrincipal claims, SubmitKycRequest request, IKycVerificationService kycService) =>
        {
            var userIdStr = claims.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
            if (!Guid.TryParse(userIdStr, out var userId))
                return Results.Unauthorized();

            var result = await kycService.SubmitKycProfileAsync(userId, request);
            return result.Success
                ? Results.Ok(new { result.Message, result.ProfileId })
                : Results.BadRequest(new { result.Message });
        }).RequireAuthorization();

        // 🔒 Get KYC Status (Authenticated)
        kycGroup.MapGet("/status", async (ClaimsPrincipal claims, IKycVerificationService kycService) =>
        {
            var userIdStr = claims.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
            if (!Guid.TryParse(userIdStr, out var userId))
                return Results.Unauthorized();

            var status = await kycService.GetKycStatusByUserIdAsync(userId);
            return status != null ? Results.Ok(status) : Results.NotFound();
        }).RequireAuthorization();

        // 🔒 Back-Office KYC Review Route
        kycGroup.MapPost("/review/{profileId:guid}", async (Guid profileId, ReviewKycRequest req, IKycVerificationService kycService) =>
        {
            var result = await kycService.ReviewKycProfileAsync(profileId, req.Approve, req.RejectionReason);
            return result.Success ? Results.Ok(new { result.Message }) : Results.BadRequest(new { result.Message });
        }).RequireAuthorization();
    }

    public void RegisterWorkflowSteps(object engine, IServiceProvider serviceProvider)
    {
        // Register KYC verification pipeline steps with ResilientDelegateEngine
    }
}