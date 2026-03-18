using System;
namespace ss.Models;

public partial class PasswordResetToken
{
    public int PasswordResetTokenId { get; set; }
    public int UserId { get; set; }
    public string Token { get; set; } = null!;
    public DateTime ExpiresAt { get; set; }
    public bool Used { get; set; }

    public virtual User? User { get; set; }
}
