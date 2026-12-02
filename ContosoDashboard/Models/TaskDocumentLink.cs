using System.ComponentModel.DataAnnotations;

namespace ContosoDashboard.Models;

public class TaskDocumentLink
{
    [Required]
    public int TaskId { get; set; }

    [Required]
    public int DocumentId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public virtual TaskItem Task { get; set; } = null!;

    public virtual Document Document { get; set; } = null!;
}
