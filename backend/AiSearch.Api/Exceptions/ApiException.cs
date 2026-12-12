namespace AiSearch.Api.Exceptions;

/// <summary>An expected failure that the error middleware turns into <c>{"code","message"}</c>.</summary>
public sealed class ApiException : Exception
{
    public ApiException(int statusCode, string code, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        StatusCode = statusCode;
        Code = code;
    }

    public int StatusCode { get; }

    public string Code { get; }
}
