namespace CleanArchitecture.Domain;

public static class ErrorCodes
{
    public const string InvalidContainerNumber = "CONTAINER_INVALID_NUMBER";
    public const string InvalidValue = "DOMAIN_INVALID_VALUE";
    public const string BusinessRule01 = "BR-01";
    public const string BusinessRule02 = "BR-02";
    public const string BusinessRule03 = "BR-03";
    public const string BusinessRule04 = "BR-04";
    public const string BusinessRule05 = "BR-05";
    public const string BusinessRule06 = "BR-06";
    public const string BusinessRule07 = "BR-07";
}

public sealed class DomainException : Exception
{
    public DomainException(string errorCode, string message) : base(message) => ErrorCode = errorCode;
    public DomainException(string errorCode, string message, Exception innerException) : base(message, innerException) => ErrorCode = errorCode;
    public string ErrorCode { get; }
}
