namespace LIFT.Models;

public sealed record AdminAiPersonVm(Guid Id, string Name, string Email, string Role);
public sealed class AdminAiLookupVm
{
    public string Kind { get; set; } = "";
    public string Message { get; set; } = "";
    public IReadOnlyList<AdminAiPersonVm> Matches { get; set; } = [];
    public AdminAiPersonVm? Person { get; set; }
    public IReadOnlyList<AdminCertificateVm> Certificates { get; set; } = [];
    public IReadOnlyList<ClientMeasurement> Measurements { get; set; } = [];
    public IReadOnlyList<ClientActivityLog> Activities { get; set; } = [];
}
