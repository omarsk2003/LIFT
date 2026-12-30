using System.ComponentModel.DataAnnotations;

namespace LIFT.Models;

public sealed class ClientFeedback
{
    public Guid Id { get; set; }
    public Guid ClientId { get; set; }
    [MaxLength(120)] public string DisplayName { get; set; } = "";
    [MaxLength(1200)] public string Body { get; set; } = "";
    public byte Rating { get; set; }
    public bool PublicationConsent { get; set; }
    public bool IsPublished { get; set; }
    public DateTimeOffset SubmittedAt { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public Guid? ReviewedBy { get; set; }
}

/// <summary>A sample story for the home page. It was not written by a client, so it is always labelled as an example.</summary>
public sealed class ExampleStory
{
    public Guid Id { get; set; }
    [MaxLength(120)] public string Name { get; set; } = "";
    [MaxLength(80)] public string Support { get; set; } = "";
    [MaxLength(200)] public string Title { get; set; } = "";
    [MaxLength(1200)] public string Body { get; set; } = "";
    [MaxLength(300)] public string ImageUrl { get; set; } = "";
    public byte Rating { get; set; } = 5;
    public bool IsPublished { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public Guid? ReviewedBy { get; set; }
}

public sealed record HomeFeedbackVm(List<ClientFeedback> Reviews, List<ExampleStory> Examples);

public sealed class ClientFeedbackForm
{
    [Required, StringLength(1200, MinimumLength = 20)] public string Body { get; set; } = "";
    [Range(1, 5)] public byte Rating { get; set; } = 5;
    public bool PublicationConsent { get; set; }
}

public sealed class ClientFeedbackVm
{
    public ClientFeedbackForm Form { get; set; } = new();
    public ClientFeedback? Existing { get; set; }
}
