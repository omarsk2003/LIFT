using LIFT.Models;

namespace LIFT.Services;

public interface INutritionVideoService
{
    Task<List<NutritionVideoGuide>> ForNutritionistAsync(Guid nutritionistId);
    Task<List<NutritionVideoGuide>> ForClientAsync(Guid clientId);
    Task<string?> SaveAsync(Guid nutritionistId, NutritionVideoUploadForm form, CancellationToken ct);
    Task<string?> ChangeVideoAsync(Guid nutritionistId, SpecialistVideoChangeForm form, CancellationToken ct);
    Task<string?> AssignAsync(Guid nutritionistId, SpecialistVideoAssignForm form, CancellationToken ct);
    Task<bool> DeleteAsync(Guid nutritionistId, Guid id, CancellationToken ct);
    Task<(Stream Stream, string ContentType)?> OpenForNutritionistAsync(Guid nutritionistId, Guid id, CancellationToken ct);
    Task<(Stream Stream, string ContentType)?> OpenForClientAsync(Guid clientId, Guid id, CancellationToken ct);
}
