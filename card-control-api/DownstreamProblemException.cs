namespace CardControlApi;

public sealed class DownstreamProblemException : Exception
{
    public DownstreamProblemException(int statusCode, string code, string detail) : base(detail)
    {
        StatusCode = statusCode;
        Code = code;
        Detail = detail;
    }

    public int StatusCode { get; }
    public string Code { get; }
    public string Detail { get; }
}
