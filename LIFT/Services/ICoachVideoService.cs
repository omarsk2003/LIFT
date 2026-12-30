using LIFT.Models;

namespace LIFT.Services;

public interface ICoachVideoService
{
    Task<List<CoachVideoGuide>> ForCoachAsync(Guid coachId);
    Task<List<CoachVideoGuide>> ForClientAsync(Guid clientId);
    Task<string?> UploadAsync(Guid coachId, CoachVideoUploadForm form, CancellationToken ct);
    Task<List<CoachVideoGuideClient>> ClientsForCoachAsync(Guid coachId);
    Task<string?> ChangeVideoAsync(Guid coachId, SpecialistVideoChangeForm form, CancellationToken ct);
    Task<string?> AssignAsync(Guid coachId, SpecialistVideoAssignForm form, CancellationToken ct);
    Task<bool> DeleteAsync(Guid coachId, Guid guideId, CancellationToken ct);
    Task<(Stream Stream, string ContentType)?> OpenForCoachAsync(Guid coachId, Guid guideId, CancellationToken ct);
    Task<(Stream Stream, string ContentType)?> OpenForClientAsync(Guid clientId, Guid guideId, CancellationToken ct);
}
