using Microsoft.AspNetCore.Identity;

namespace MindSprintAI_ASP.NET_MVC.Data.Entities;

public enum AvatarSource { None = 0, Google = 1, Upload = 2 }

public class ApplicationUser : IdentityUser
{
    public string DisplayName { get; set; } = "";
    public string? AvatarUrl { get; set; }
    public AvatarSource AvatarSource { get; set; }
    public bool AvatarHidden { get; set; }
    public DateTime? AvatarUpdatedAt { get; set; }
    public DateTime? DisplayNameChangedAt { get; set; }

    public UserMode CurrentMode { get; set; } = UserMode.Learner;

    public bool IsSystemAdmin { get; set; }
    public bool IsGuest { get; set; }
    public bool EmailRemindersEnabled { get; set; } = true;
    public bool SrsBellEnabled { get; set; } = true;
    public bool DeviceChangeBellEnabled { get; set; }
    public bool ScreenLeaveBellEnabled { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? PolicyAcceptedAt { get; set; }
    public int? PolicyVersion { get; set; }
    public DateTime? DeletedAt { get; set; }
}
