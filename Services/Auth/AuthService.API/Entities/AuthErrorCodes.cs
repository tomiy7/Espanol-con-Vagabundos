namespace AuthService.API.Entities;

public class AuthErrorCodes
{
    public const string EmailExists = "EMAIL_EXISTS";
    public const string UsernameExists = "USERNAME_EXISTS";
    public const string InvalidCredentials = "INVALID_CREDENTIALS";
    public const string InvalidRefreshToken = "INVALID_REFRESH_TOKEN";
    public const string UserNotFound = "USER_NOT_FOUND";
    public const string EmailNotConfirmed = "EMAIL_NOT_CONFIRMED";
    public const string InvalidToken = "INVALID_TOKEN";
    public const string InvalidRole = "INVALID_ROLE";
    public const string InvalidSearch = "INVALID_SEARCH";
    public const string CannotChangeOwnRole = "CANNOT_CHANGE_OWN_ROLE";
}