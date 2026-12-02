using System.ComponentModel.DataAnnotations;

namespace ContosoDashboard.Models;

public class DocumentDelivery
{
    [Key]
    public int DocumentDeliveryId { get; set; }

    public int? DocumentId { get; set; }

    [Required]
    public DocumentWorkKind Kind { get; set; }

    public int? RecipientUserId { get; set; }

    [Required]
    [MaxLength(200)]
    public string IdempotencyKey { get; set; } = string.Empty;

    [Required]
    public DocumentWorkStatus Status { get; set; } = DocumentWorkStatus.Pending;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime NextAttemptAt { get; set; } = DateTime.UtcNow;

    public DateTime? CompletedAt { get; set; }

    public int AttemptCount { get; set; }

    [MaxLength(100)]
    public string? ErrorCode { get; set; }
}

public enum DocumentWorkKind
{
    ShareNotification,
    ProjectUploadNotification,
    DeleteCleanup
}

public enum DocumentWorkStatus
{
    Pending,
    Completed
}
