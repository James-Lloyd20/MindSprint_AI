namespace MindSprintAI_ASP.NET_MVC.Models;

public record JoinQrModel(string Code, string JoinUrl, string JoinPageUrl);

public record QrPopupModel(string Id, string Title, JoinQrModel Join, string PrintUrl);
