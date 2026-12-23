using RangePass.Api.Data;

namespace RangePass.Api.Firearms;

/// <summary>Body for creating or updating a firearm. Only Make and Model are required.</summary>
public sealed record FirearmRequest(string? Make, string? Model, string? SerialNumber, string? Nickname);

public sealed record FirearmResponse(
    Guid Id,
    string Make,
    string Model,
    string? SerialNumber,
    string? Nickname,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc)
{
    public static FirearmResponse From(UserFirearm firearm) => new(
        firearm.Id,
        firearm.Make,
        firearm.Model,
        firearm.SerialNumber,
        firearm.Nickname,
        firearm.CreatedAtUtc,
        firearm.UpdatedAtUtc);
}

/// <summary>A request after trimming. Blank optional fields become null.</summary>
public sealed record ValidFirearm(string Make, string Model, string? SerialNumber, string? Nickname)
{
    public void ApplyTo(UserFirearm firearm)
    {
        firearm.Make = Make;
        firearm.Model = Model;
        firearm.SerialNumber = SerialNumber;
        firearm.Nickname = Nickname;
    }
}

public static class FirearmRequestValidator
{
    /// <summary>
    /// Trims every field and checks required fields and lengths against the database limits.
    /// Returns the cleaned values, or validation errors keyed by field name.
    /// </summary>
    public static (ValidFirearm? Firearm, Dictionary<string, string[]> Errors) Validate(FirearmRequest? request)
    {
        var errors = new Dictionary<string, string[]>();

        var make = Required(request?.Make, nameof(FirearmRequest.Make), UserFirearm.MakeMaxLength, errors);
        var model = Required(request?.Model, nameof(FirearmRequest.Model), UserFirearm.ModelMaxLength, errors);
        var serialNumber = Optional(request?.SerialNumber, nameof(FirearmRequest.SerialNumber), UserFirearm.SerialNumberMaxLength, errors);
        var nickname = Optional(request?.Nickname, nameof(FirearmRequest.Nickname), UserFirearm.NicknameMaxLength, errors);

        return errors.Count > 0
            ? (null, errors)
            : (new ValidFirearm(make!, model!, serialNumber, nickname), errors);
    }

    private static string? Required(string? value, string field, int maxLength, Dictionary<string, string[]> errors)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            errors[field] = [$"{field} is required."];
            return null;
        }

        return CheckLength(trimmed, field, maxLength, errors);
    }

    private static string? Optional(string? value, string field, int maxLength, Dictionary<string, string[]> errors)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : CheckLength(trimmed, field, maxLength, errors);
    }

    private static string? CheckLength(string value, string field, int maxLength, Dictionary<string, string[]> errors)
    {
        if (value.Length <= maxLength)
            return value;

        errors[field] = [$"{field} must be {maxLength} characters or fewer."];
        return null;
    }
}
