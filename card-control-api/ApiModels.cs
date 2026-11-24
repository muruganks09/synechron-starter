namespace CardControlApi;

public sealed record CardActionRequest(string? EncryptedPan, string? CorporateId);
public sealed record TokeniseResponse(string CardToken);
public sealed record ChangeRequest(string InitiatingUser, string Channel);
public sealed record CardResponse(
    string CardToken,
    string? CorporateId,
    string CardholderName,
    string MaskedPan,
    string Status,
    DateTimeOffset UpdatedAt);
