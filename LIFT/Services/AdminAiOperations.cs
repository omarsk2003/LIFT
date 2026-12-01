using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using LIFT.Models;
using LIFT.Data;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Services;

public sealed class AdminAiOperations(IAdminService admin, IAdminAccountsService accounts,
    IAdminCatalogService catalog, IAdminSupportService support, IAdminChangesService changes, LiftDbContext db)
{
    public static readonly IReadOnlyDictionary<string, Type> Forms = new Dictionary<string, Type>
    {
        ["edit_client"] = typeof(AdminClientEditForm),
        ["set_account_status"] = typeof(AdminAccountStatusForm),
        ["review_specialist"] = typeof(AdminSpecialistDecisionForm),
        ["create_admin"] = typeof(CreateAdminForm),
        ["set_admin_status"] = typeof(AdminStatusForm),
        ["change_own_password"] = typeof(AdminPasswordForm),
        ["update_price"] = typeof(AdminPriceForm),
        ["save_promo"] = typeof(AdminPromoForm),
        ["toggle_promo"] = typeof(AdminPromoToggleForm),
        ["reply_support"] = typeof(AdminReplyForm),
        ["close_support"] = typeof(AdminCloseThreadForm),
        ["set_contact_status"] = typeof(AdminContactStatusForm),
        ["decide_change"] = typeof(AdminChangeDecisionForm)
        , ["update_profile_photo"] = typeof(AdminAiPhotoForm)
    };

    public static string Instructions => string.Join("\n", Forms.Select(entry =>
        entry.Key + ": parameters { " + string.Join(", ", entry.Value.GetProperties()
            .Where(p => !p.Name.Contains("Password")).Select(p => p.Name + " (" + p.PropertyType.Name + ")")) + " }"));

    public async Task<string?> ExecuteAsync(AdminAiDraft draft, string? password, string? currentPassword, IFormFile? photo,
        Guid actor, CancellationToken ct)
    {
        if (!Forms.TryGetValue(draft.Action, out var type) || draft.Parameters is null) return "Unsupported action or missing parameters.";
        object? form;
        try { form = draft.Parameters.Value.Deserialize(type, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }); }
        catch (JsonException) { return "Invalid action parameters. Ask the assistant to prepare the action again."; }
        if (form is CreateAdminForm create) create.Password = password ?? "";
        if (form is AdminClientEditForm edit)
        {
            var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == edit.UserId && x.Role == "client", ct);
            if (user is null) return "Client not found.";
            var fields = draft.Parameters.Value.EnumerateObject().Select(x => x.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (!fields.Contains("FullName")) edit.FullName = user.FullName;
            if (!fields.Contains("Email")) edit.Email = user.Email;
            if (!fields.Contains("Status")) edit.Status = user.Status;
            if (!fields.Contains("Phone")) edit.Phone = user.Phone;
            if (!fields.Contains("BirthDate")) edit.BirthDate = await db.ClientProfiles.Where(x => x.UserId == user.Id).Select(x => x.BirthDate).SingleOrDefaultAsync(ct);
        }
        if (form is AdminPasswordForm own)
        {
            own.CurrentPassword = currentPassword ?? "";
            own.NewPassword = password ?? "";
            own.ConfirmPassword = password ?? "";
        }
        var errors = new List<ValidationResult>();
        if (form is null || !Validator.TryValidateObject(form, new ValidationContext(form), errors, true))
            return string.Join(" ", errors.Select(x => x.ErrorMessage).DefaultIfEmpty("Invalid parameters."));
        if (type.GetProperties().Any(p => p.PropertyType == typeof(Guid) && (Guid)p.GetValue(form)! == Guid.Empty))
            return "Select an existing record before confirming.";
        return form switch
        {
            AdminClientEditForm x => await admin.EditClientAsync(x, actor, ct),
            AdminAccountStatusForm x => await admin.ChangeAccountStatusAsync(x, actor, ct),
            AdminSpecialistDecisionForm x => await admin.ReviewSpecialistAsync(x, actor, ct),
            CreateAdminForm x => await accounts.CreateAsync(x, actor, ct),
            AdminStatusForm x => await accounts.SetStatusAsync(x, actor, ct),
            AdminPasswordForm x => await accounts.ChangePasswordAsync(x, actor, ct),
            AdminPriceForm x => await catalog.UpdatePriceAsync(x, actor, ct),
            AdminPromoForm x => await catalog.SavePromoAsync(x, actor, ct),
            AdminPromoToggleForm x => await catalog.TogglePromoAsync(x.Id, actor, ct),
            AdminReplyForm x => await support.ReplyAsync(x, actor, ct),
            AdminCloseThreadForm x => await support.CloseAsync(x.ConversationId, actor, ct),
            AdminContactStatusForm x => await support.SetContactStatusAsync(x, actor, ct),
            AdminChangeDecisionForm x => await changes.DecideAsync(x, actor, ct),
            AdminAiPhotoForm => await accounts.SavePhotoAsync(actor, photo, ct),
            _ => "Unsupported action."
        };
    }
}
