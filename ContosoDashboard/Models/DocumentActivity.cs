using System.ComponentModel.DataAnnotations;

namespace ContosoDashboard.Models;

public class DocumentActivity
{
    [Key]
    public int DocumentActivityId { get; set; }

    public int? DocumentId { get; set; }

    public int? ActorUserId { get; set; }

    [Required]
    [MaxLength(30)]
    public string Action { get; set; } = string.Empty;

    public DateTime OccurredAt { get; set; } = DateTime.UtcNow;

    [Required]
    [MaxLength(20)]
    public string Outcome { get; set; } = string.Empty;

    [MaxLength(100)]
    public string? DiagnosticCode { get; set; }
}
