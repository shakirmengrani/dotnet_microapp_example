using brokerage.Contract;
using Microsoft.AspNetCore.Builder; // Added for routing extensions
using Microsoft.AspNetCore.Http;    // 👇 ADD THIS FOR 'Results'
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Driver;

namespace brokerage.identity;

public class Identity : IAppModule
{
    public override string Name => "Identity Module";
    public override string TechnicalName => "identity";

    public override void ConfigureServices(IServiceCollection services)
    {
        // Register any services specific to the Identity module here
        // For example, you might register a user service or authentication service
        services.AddScoped<UserService>();
        ServiceTypeRegistry.Register("UserService", typeof(UserService)); // Register the service in the registry
    }

    public override void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/identity").WithTags("Identity & KYC Engine");

        // 1. REGISTER NEW USER
        group.MapPost("/register", async (UserProfile newUser, UserService userService) =>
        {
            var success = await userService.RegisterUserAsync(newUser);
            if (!success) return Results.Conflict("Email already exists.");
            return Results.Ok(new { Message = "User registered successfully.", UserId = newUser.Id });
        });

        // 2. SUBMIT KYC DOCUMENTATION
        group.MapPost("/kyc/submit", async (KycSubmission submission, UserService userService) =>
        {
            var success = await userService.SubmitKycDocumentsAsync(submission);
            if (success is IResult result) return result;
            return Results.Ok(new { Message = "KYC documents submitted. Status is now Pending Verification."});
        });

        // 3. ADMIN / BROKER APPROVAL GATE
        group.MapPost("/kyc/verify", async (string userId, bool approve, string? reason, UserService userService) =>
        {
            var success = await userService.VerifyKycAsync(userId, approve, reason);
            if (success is IResult result) return result;
            return Results.Ok(new { Message = approve ? "KYC Approved." : "KYC Rejected.", Reason = reason });
        });

        group.MapGet("/kyc/status/update", async (string userId, KycStatus newStatus, UserService userService) =>
        {
            var success = await userService.UpdateKycStatusAsync(userId, newStatus);
            if (!success) return Results.NotFound("User not found.");
            return Results.Ok(new { Message = $"User KYC status updated to: {newStatus}" });
        });

        group.MapGet("/user/{email}", async (string email, UserService userService) =>
        {
            var user = await userService.GetUserByEmailAsync(email);
            if (user == null) return Results.NotFound("User not found.");
            return Results.Ok(user);
        });

        group.MapGet("/user/id/{userId}", async (string userId, UserService userService) =>
        {
            var user = await userService.GetUserByIdAsync(userId);
            if (user == null) return Results.NotFound("User not found.");
            return Results.Ok(user);
        });

        
    }

}
