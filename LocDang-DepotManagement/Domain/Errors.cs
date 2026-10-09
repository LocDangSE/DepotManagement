namespace CleanArchitecture.Domain;

public static class ErrorCodes
{
    public const string InvalidContainerNumber = "CONTAINER_INVALID_NUMBER";
    public const string InvalidValue = "DOMAIN_INVALID_VALUE";
    public const string AuthenticationFailed = "AUTHENTICATION_FAILED";
    public const string UsernameAlreadyExists = "USERNAME_ALREADY_EXISTS";
    public const string BusinessRule01 = "BR-01";
    public const string BusinessRule02 = "BR-02";
    public const string BusinessRule03 = "BR-03";
    public const string BusinessRule04 = "BR-04";
    public const string BusinessRule05 = "BR-05";
    public const string BusinessRule06 = "BR-06";
    public const string BusinessRule07 = "BR-07";
    public const string BusinessRule08 = "BR-08";
    public const string BusinessRule09 = "BR-09";
    public const string BusinessRule10 = "BR-10";
    public const string BusinessRule11 = "BR-11";
    public const string BusinessRule12 = "BR-12";
    public const string BusinessRule13 = "BR-13";
}

public sealed class DomainException : Exception
{
    public DomainException(string errorCode, string message) : base(message) => ErrorCode = errorCode;
    public DomainException(string errorCode, string message, Exception innerException) : base(message, innerException) => ErrorCode = errorCode;
    public string ErrorCode { get; }
}
