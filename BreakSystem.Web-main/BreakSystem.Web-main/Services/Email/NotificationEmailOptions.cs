namespace BreakSystem.Web.Services.Email;

public sealed class NotificationEmailOptions
{
    public bool Enabled { get; set; } = true;

    public string BaseUrl { get; set; } = "http://localhost:5233";
}
