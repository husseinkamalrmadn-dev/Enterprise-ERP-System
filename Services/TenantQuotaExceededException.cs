namespace EnterpriseERP.API.Services;

public sealed class TenantQuotaExceededException : Exception
{
    public TenantQuotaExceededException(string code, string message) : base(message)
    {
        Code = code;
    }

    public string Code { get; }
}
