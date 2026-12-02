using System.ComponentModel.DataAnnotations;

namespace ContosoDashboard.Models;

public class DocumentShare
{
    [Key]
    public int DocumentShareId { get; set; }

    [Required]
    public int DocumentId { get; set; }

    [Required]
    public int GrantedByUserId { get; set; }

    public int? RecipientUserId { get; set; }

    [MaxLength(100)]
    public string? RecipientDepartment { get; set; }

    public DateTime GrantedAt { get; set; } = DateTime.UtcNow;

    public virtual Document Document { get; set; } = null!;

    public virtual User GrantedByUser { get; set; } = null!;

    public virtual User? RecipientUser { get; set; }
}
