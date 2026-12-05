namespace Gym.Contracts;

public sealed record LoginRequest(string Username, string Password);

/// <summary>The token, the staff member and (H2) his effective permissions; an app opens only with <c>app.&lt;app&gt;</c>.</summary>
public sealed record LoginResponse(string Token, DateTime ExpiresAt, StaffDto Staff, AccessDto? Access = null);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed record SetupStatusResponse(bool NeedsSetup);

/// <summary>First-run setup: creates the first admin login. Only works while there is no admin.</summary>
public sealed record SetupAdminRequest(string FullName, string Username, string Password);
