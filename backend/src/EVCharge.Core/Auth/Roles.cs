namespace EVCharge.Core.Auth;

public static class Roles
{
    /// <summary>Charges a vehicle: the mobile app's users. Every account has this role.</summary>
    public const string Driver = "Driver";

    /// <summary>Runs the stations of one operator (see <c>AppUser.OperatorId</c>).</summary>
    public const string Manager = "Manager";

    /// <summary>Runs the platform.</summary>
    public const string Admin = "Admin";

    public static readonly string[] All = [Driver, Manager, Admin];
}

/// <summary>Claim types the API adds to access tokens besides the standard ones.</summary>
public static class AppClaims
{
    public const string OperatorId = "operator_id";
}
