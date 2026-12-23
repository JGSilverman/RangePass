using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using RangePass.Api.Data;
using RangePass.Api.DataAccess;
using RangePass.Api.Security;

namespace RangePass.Api.Firearms;

/// <summary>
/// CRUD endpoints for firearms under /api/v1/firearms.
/// A general user can do every operation on their own firearms only.
/// An Admin can do every operation on anyone's firearms: list and create take an optional
/// ?userId= to act for another user, and get, update and delete work on any firearm ID.
/// A single firearm the caller may not access returns 404, the same as one that doesn't exist,
/// so IDs belonging to other users can't be probed. Asking to list or create for another user
/// without being an Admin returns 403.
/// </summary>
public static class UserFirearmEndpoints
{
    public static RouteGroupBuilder MapUserFirearmEndpoints(this RouteGroupBuilder api)
    {
        var firearms = api.MapGroup("/firearms").WithTags("Firearms");

        firearms.MapGet("/", ListFirearms)
            .WithName("ListFirearms")
            .WithSummary("Firearms of the signed-in user, or of ?userId= (Admin only)")
            .Produces<List<FirearmResponse>>()
            .Produces(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        firearms.MapGet("/{id:guid}", GetFirearm)
            .WithName("GetFirearm")
            .WithSummary("One firearm (owner or Admin)")
            .Produces<FirearmResponse>()
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status404NotFound);

        firearms.MapPost("/", CreateFirearm)
            .WithName("CreateFirearm")
            .WithSummary("Add a firearm for the signed-in user, or for ?userId= (Admin only)")
            .Produces<FirearmResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .Produces(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        firearms.MapPut("/{id:guid}", UpdateFirearm)
            .WithName("UpdateFirearm")
            .WithSummary("Update a firearm (owner or Admin)")
            .Produces<FirearmResponse>()
            .ProducesValidationProblem()
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status404NotFound);

        firearms.MapDelete("/{id:guid}", DeleteFirearm)
            .WithName("DeleteFirearm")
            .WithSummary("Delete a firearm (owner or Admin)")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status404NotFound);

        return api;
    }

    [Authorize]
    private static async Task<IResult> ListFirearms(
        string? userId,
        ClaimsPrincipal user,
        IRepository<UserFirearm> firearms,
        UserRolesRepository userRoles,
        UserManager<ApplicationUser> users)
    {
        var (ownerId, problem) = await ResolveOwner(userId, user, userRoles, users);
        if (problem is not null)
            return problem;

        var owned = await firearms.GetMany(x => x.UserId == ownerId);

        return Results.Ok(owned
            .OrderBy(x => x.CreatedAtUtc)
            .Select(FirearmResponse.From)
            .ToList());
    }

    [Authorize]
    private static async Task<IResult> GetFirearm(
        Guid id, ClaimsPrincipal user, IRepository<UserFirearm> firearms, UserRolesRepository userRoles)
    {
        var firearm = await FindAccessibleFirearm(id, user, firearms, userRoles);

        return firearm is null ? Results.NotFound() : Results.Ok(FirearmResponse.From(firearm));
    }

    [Authorize]
    private static async Task<IResult> CreateFirearm(
        string? userId,
        FirearmRequest request,
        ClaimsPrincipal user,
        IRepository<UserFirearm> firearms,
        UserRolesRepository userRoles,
        UserManager<ApplicationUser> users)
    {
        var (ownerId, problem) = await ResolveOwner(userId, user, userRoles, users);
        if (problem is not null)
            return problem;

        var (valid, errors) = FirearmRequestValidator.Validate(request);
        if (valid is null)
            return Results.ValidationProblem(errors);

        // The owner comes from the token, or from ?userId= for an Admin; never from the body.
        var firearm = new UserFirearm { UserId = ownerId! };
        valid.ApplyTo(firearm);

        var created = await firearms.InsertOne(firearm);
        return Results.Created($"/api/v1/firearms/{created.Id}", FirearmResponse.From(created));
    }

    [Authorize]
    private static async Task<IResult> UpdateFirearm(
        Guid id,
        FirearmRequest request,
        ClaimsPrincipal user,
        IRepository<UserFirearm> firearms,
        UserRolesRepository userRoles)
    {
        var firearm = await FindAccessibleFirearm(id, user, firearms, userRoles);
        if (firearm is null)
            return Results.NotFound();

        var (valid, errors) = FirearmRequestValidator.Validate(request);
        if (valid is null)
            return Results.ValidationProblem(errors);

        valid.ApplyTo(firearm);
        await firearms.UpdateOne(firearm);

        var updated = await firearms.GetOne(x => x.Id == id);
        return updated is null ? Results.NotFound() : Results.Ok(FirearmResponse.From(updated));
    }

    [Authorize]
    private static async Task<IResult> DeleteFirearm(
        Guid id, ClaimsPrincipal user, IRepository<UserFirearm> firearms, UserRolesRepository userRoles)
    {
        var firearm = await FindAccessibleFirearm(id, user, firearms, userRoles);
        if (firearm is null)
            return Results.NotFound();

        await firearms.DeleteOne(firearm);
        return Results.NoContent();
    }

    /// <summary>
    /// Works out whose firearms a list or create acts on. No ?userId= (or the caller's own ID)
    /// means the caller. Another user's ID needs the Admin role (403 otherwise) and must belong
    /// to a real user (404 otherwise).
    /// </summary>
    private static async Task<(string? OwnerId, IResult? Problem)> ResolveOwner(
        string? requestedUserId,
        ClaimsPrincipal user,
        UserRolesRepository userRoles,
        UserManager<ApplicationUser> users)
    {
        var callerId = user.GetUserId();
        if (string.IsNullOrWhiteSpace(requestedUserId) || requestedUserId == callerId)
            return (callerId, null);

        if (!await IsAdmin(callerId, userRoles))
            return (null, Results.Problem(
                statusCode: StatusCodes.Status403Forbidden,
                title: "Forbidden",
                detail: "Only an Admin can manage another user's firearms."));

        if (await users.FindByIdAsync(requestedUserId) is null)
            return (null, Results.Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Not Found",
                detail: "User not found."));

        return (requestedUserId, null);
    }

    private static async Task<bool> IsAdmin(string userId, UserRolesRepository userRoles)
    {
        IList<string> currentRoles = await userRoles.GetUserRoles(userId);
        return currentRoles.Contains(RoleNames.Admin);
    }

    /// <summary>
    /// Loads the firearm if it exists and the caller owns it or is an Admin; otherwise null.
    /// Roles are read from the database, so removing someone's Admin role takes effect at once.
    /// </summary>
    private static async Task<UserFirearm?> FindAccessibleFirearm(
        Guid id, ClaimsPrincipal user, IRepository<UserFirearm> firearms, UserRolesRepository userRoles)
    {
        var firearm = await firearms.GetOne(x => x.Id == id);
        if (firearm is null)
            return null;

        var userId = user.GetUserId();
        if (firearm.UserId == userId)
            return firearm;

        return await IsAdmin(userId, userRoles) ? firearm : null;
    }
}
