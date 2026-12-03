namespace MindSprintAI_ASP.NET_MVC.Services;

public class BusinessException(string message) : Exception(message);

public class ForbiddenException() : Exception("Bạn không có quyền thực hiện thao tác này.");
