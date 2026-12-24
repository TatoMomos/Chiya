namespace Chiya.Api.Dtos.Auth;

public record GoogleLoginRequest(string IdToken);

public record RefreshRequest(string RefreshToken);

public record AuthUserDto(Guid Id, string Username, string FullName, bool IsNewUser);

public record AuthResponse(string AccessToken, string RefreshToken, int ExpiresIn, AuthUserDto User);
