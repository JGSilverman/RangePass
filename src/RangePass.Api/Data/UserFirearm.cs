namespace RangePass.Api.Data;

/// <summary>A firearm in a user's inventory. Every firearm belongs to exactly one user.</summary>
public sealed class UserFirearm
{
    public const int MakeMaxLength = 100;
    public const int ModelMaxLength = 100;
    public const int SerialNumberMaxLength = 64;
    public const int NicknameMaxLength = 100;

    public Guid Id { get; set; } = Guid.NewGuid();

    public string UserId { get; set; } = "";
    public ApplicationUser? User { get; set; }

    public string Make { get; set; } = "";
    public string Model { get; set; } = "";

    /// <summary>Optional. Sensitive: never log it or return it to anyone but the owner.</summary>
    public string? SerialNumber { get; set; }

    public string? Nickname { get; set; }

    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
