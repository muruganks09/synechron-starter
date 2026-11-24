namespace CardControlApi;

public static class ApiErrors
{
    public static IResult Problem(HttpContext context, int status, string code, string detail) =>
        Results.Problem(title: code, detail: detail, statusCode: status,
            extensions: new Dictionary<string, object?> { ["code"] = code });
}
