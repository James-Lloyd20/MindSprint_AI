using System.Security.Claims;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MindSprintAI_ASP.NET_MVC.Data;
using MindSprintAI_ASP.NET_MVC.Data.Entities;
using MindSprintAI_ASP.NET_MVC.Services;

namespace MindSprintAI_ASP.NET_MVC.Controllers.Api;

// REST API v1 (người dùng chốt mức A, 03/12/2026). Mỗi action chỉ nhận dữ liệu, gọi đúng service mà trang web đang dùng
// (quy tắc nghiệp vụ + kiểm tra quyền nằm ở service), rồi trả JSON. Xác thực: cùng phiên đăng nhập (cookie) với trang web;
// POST/PUT/PATCH/DELETE phải gửi header RequestVerificationToken (chống giả mạo, như mọi form của hệ thống).
// Lỗi trả theo ProblemDetails (RFC 7807): 400 dữ liệu/nghiệp vụ, 401 chưa đăng nhập, 403 không đủ quyền, 404 không có.
[ApiController, Authorize, Produces("application/json")]
public abstract class ApiBase : ControllerBase
{
    public const int MaxPageSize = 100;
    protected string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    protected static PageResult<T> Paged<T>(IEnumerable<T> items, int page, int pageSize)
    {
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);
        var all = items as IReadOnlyList<T> ?? items.ToList();
        var pages = Math.Max(1, (int)Math.Ceiling(all.Count / (double)pageSize));
        page = Math.Clamp(page, 1, pages);
        return new(all.Skip((page - 1) * pageSize).Take(pageSize).ToList(), page, pageSize, all.Count, pages);
    }

    // Tìm không phân biệt hoa thường và dấu ("huong" khớp "Hương").
    protected static bool Matches(string? text, string? q) =>
        string.IsNullOrWhiteSpace(q) || Fold(text).Contains(Fold(q.Trim()));
    private static string Fold(string? text) => new string((text ?? "").Normalize(System.Text.NormalizationForm.FormD)
        .Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark).ToArray())
        .Replace('đ', 'd').Replace('Đ', 'D').ToLowerInvariant();
}

public record PageResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total, int TotalPages);

// ---------------- Hồ sơ người dùng ----------------
public record MeDto(string Id, string? Email, string DisplayName, string Mode, bool IsAdmin, DateTime CreatedAt, DateTime? NextRenameAt);
public record RenameInput(string? DisplayName);

[Route("api/v1/me"), Tags("Tài khoản")]
public class MeApiController(UserManagerAccessor users, ProfileService profile) : ApiBase
{
    /// <summary>Xem thông tin tài khoản đang đăng nhập.</summary>
    [HttpGet]
    public async Task<MeDto> Get()
    {
        var u = await users.FindAsync(UserId);
        return new(u.Id, u.Email, u.DisplayName, u.CurrentMode.ToString(), u.IsSystemAdmin, u.CreatedAt, profile.NextRenameAt(u));
    }

    /// <summary>Đổi tên hiển thị (như lúc đăng ký, mỗi lần cách nhau ít nhất 7 ngày).</summary>
    [HttpPut]
    public async Task<IActionResult> Rename(RenameInput input) { await profile.RenameAsync(UserId, input.DisplayName); return NoContent(); }
}

// Đọc người dùng không theo dõi thay đổi (tránh giữ bản cũ sau ExecuteUpdate của ProfileService).
public sealed class UserManagerAccessor(AppDbContext db)
{
    public async Task<ApplicationUser> FindAsync(string id) =>
        await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id) ?? throw new ForbiddenException();
}

// ---------------- Bộ học ----------------
public record StudySetDto(int Id, string Title, string? Category, DateTime CreatedAt);
public record StudySetInput(string? Title, string? Category);

[Route("api/v1/study-sets"), Tags("Bộ học")]
public class StudySetsApiController(StudyLibraryService library, TrashService trash) : ApiBase
{
    private static StudySetDto Dto(StudySet s) => new(s.Id, s.Title, s.Category, s.CreatedAt);

    /// <summary>Danh sách bộ học của tôi: tìm theo tên (q), lọc theo danh mục (category), phân trang.</summary>
    [HttpGet]
    public async Task<PageResult<StudySetDto>> List(string? q, string? category, int page = 1, int pageSize = 20) =>
        Paged((await library.ListOwnedAsync(UserId))
            .Where(s => Matches(s.Title, q) && (string.IsNullOrWhiteSpace(category) || string.Equals(s.Category, category.Trim(), StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(s => s.CreatedAt).Select(Dto), page, pageSize);

    [HttpGet("{id:int}")]
    public async Task<StudySetDto> Get(int id) => Dto(await library.GetOwnedStudySetAsync(id, UserId));

    [HttpPost]
    public async Task<ActionResult<StudySetDto>> Create(StudySetInput input)
    {
        var set = await library.CreateStudySetAsync(input.Title ?? "", UserId, input.Category);
        return CreatedAtAction(nameof(Get), new { id = set.Id }, Dto(set));
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, StudySetInput input) { await library.RenameStudySetAsync(id, input.Title ?? "", UserId, input.Category); return NoContent(); }

    /// <summary>Xóa vào thùng rác (khôi phục được trong 30 ngày).</summary>
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id) { await library.DeleteStudySetAsync(id, UserId); return NoContent(); }

    [HttpPost("{id:int}/restore")]
    public async Task<IActionResult> Restore(int id) { await trash.RestoreAsync(TrashKind.StudySet, id, UserId); return NoContent(); }
}

// ---------------- Thẻ ghi nhớ ----------------
public record FlashcardDto(int Id, string Front, string Back, string? Example);
public record FlashcardInput(string? Front, string? Back, string? Example);
public record ReviewInput([property: JsonConverter(typeof(JsonStringEnumConverter))] FlashcardRating Rating);
public record ReviewResult(int Studied, int Total, int? DueCount, DateOnly? NextDueDate);

[Route("api/v1/study-sets/{setId:int}/flashcards"), Tags("Thẻ ghi nhớ")]
public class FlashcardsApiController(FlashcardService cards) : ApiBase
{
    [HttpGet]
    public async Task<PageResult<FlashcardDto>> List(int setId, string? q, int page = 1, int pageSize = 50) =>
        Paged((await cards.GetEditorAsync(setId, UserId)).Cards.Where(c => Matches(c.Front + " " + c.Back, q))
            .Select(c => new FlashcardDto(c.Id, c.Front, c.Back, c.Example)), page, pageSize);

    [HttpPost]
    public async Task<ActionResult<FlashcardDto>> Create(int setId, FlashcardInput input)
    {
        var id = await cards.SaveAsync(setId, null, input.Front, input.Back, UserId, input.Example);
        return Created($"/api/v1/study-sets/{setId}/flashcards/{id}", new FlashcardDto(id, input.Front!.Trim(), input.Back!.Trim(), input.Example));
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int setId, int id, FlashcardInput input) { await cards.SaveAsync(setId, id, input.Front, input.Back, UserId, input.Example); return NoContent(); }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int setId, int id) { await cards.DeleteAsync(setId, id, UserId); return NoContent(); }

    /// <summary>Tự đánh giá khi ôn: Remembered (Đã nhớ) hoặc NotRemembered (Chưa nhớ).</summary>
    [HttpPost("{id:int}/review")]
    public async Task<ReviewResult> Review(int setId, int id, ReviewInput input)
    {
        var (counts, _) = await cards.RateAsync(setId, null, id, input.Rating, UserId);
        return new(counts.Studied, counts.Total, counts.DueCount, counts.NextDueDate);
    }
}

// ---------------- Công việc (Kanban) ----------------
public record TaskDto(int Id, string Title, string? Description, string Status, string Priority, int Position, DateTime? DueDate);
public record TaskMoveInput([property: JsonConverter(typeof(JsonStringEnumConverter))] KanbanStatus Status, int Position);
public record TaskInput(string? Title, string? Description, DateTime? DueDate,
    [property: JsonConverter(typeof(JsonStringEnumConverter))] KanbanPriority? Priority = null,
    [property: JsonConverter(typeof(JsonStringEnumConverter))] KanbanStatus? Status = null);

[Route("api/v1/tasks"), Tags("Công việc (Kanban)")]
public class TasksApiController(KanbanService kanban) : ApiBase
{
    private static TaskDto Dto(KanbanTask t) => new(t.Id, t.Title, t.Description, t.Status.ToString(), t.Priority.ToString(), t.Position, t.DueDate);

    /// <summary>Danh sách công việc: tìm (q), lọc theo cột (status: Todo/Doing/Done), phân trang.</summary>
    [HttpGet]
    public async Task<PageResult<TaskDto>> List(string? q, [FromQuery] KanbanStatus? status, int page = 1, int pageSize = 50) =>
        Paged((await kanban.ListAsync(UserId)).Where(t => Matches(t.Title + " " + t.Description, q) && (status == null || t.Status == status))
            .OrderBy(t => t.Status).ThenBy(t => t.Position).Select(Dto), page, pageSize);

    [HttpPost]
    public async Task<ActionResult<TaskDto>> Create(TaskInput input)
    {
        var t = await kanban.CreateAsync(UserId, new(input.Title, input.Description, input.DueDate, input.Priority, input.Status));
        return Created($"/api/v1/tasks/{t.Id}", Dto(t));
    }

    [HttpPut("{id:int}")]
    public async Task<TaskDto> Update(int id, TaskInput input) =>
        Dto(await kanban.UpdateAsync(UserId, id, new(input.Title, input.Description, input.DueDate, input.Priority, input.Status)));

    /// <summary>Chuyển cột / đổi thứ tự (dùng cho kéo thả trên bảng Kanban).</summary>
    [HttpPatch("{id:int}/move")]
    public async Task<TaskDto> Move(int id, TaskMoveInput input) => Dto(await kanban.MoveAsync(UserId, id, input.Status, input.Position));

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id) { await kanban.DeleteAsync(UserId, id); return NoContent(); }
}

// ---------------- Lịch học ----------------
public record SlotDto(int Id, string DayOfWeek, string StartTime, string EndTime, string Topic, string? Note);
public record SlotInput([property: JsonConverter(typeof(JsonStringEnumConverter))] DayOfWeek? DayOfWeek, TimeOnly? StartTime, TimeOnly? EndTime,
    [property: JsonConverter(typeof(JsonStringEnumConverter))] StudyTopic? Topic, string? Note);

[Route("api/v1/schedule"), Tags("Lịch học")]
public class ScheduleApiController(StudyScheduleService plan) : ApiBase
{
    private static SlotDto Dto(StudySlot s) => new(s.Id, s.DayOfWeek.ToString(), s.StartTime.ToString("HH:mm"), s.EndTime.ToString("HH:mm"), s.Topic.ToString(), s.Note);
    private static StudySlotInput In(SlotInput i) => new(i.DayOfWeek, i.StartTime, i.EndTime, i.Topic, i.Note);

    [HttpGet]
    public async Task<IEnumerable<SlotDto>> List() => (await plan.ListAsync(UserId)).Select(Dto);

    [HttpPost]
    public async Task<ActionResult<SlotDto>> Create(SlotInput input) { var s = await plan.CreateAsync(UserId, In(input)); return Created($"/api/v1/schedule/{s.Id}", Dto(s)); }

    [HttpPut("{id:int}")]
    public async Task<SlotDto> Update(int id, SlotInput input) => Dto(await plan.UpdateAsync(UserId, id, In(input)));

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id) { await plan.DeleteAsync(UserId, id); return NoContent(); }
}

// ---------------- Sổ tay AI ----------------
public record NotebookDto(int Id, string Title, int Sources, int Notes, DateTime CreatedAt);
public record NotebookDetail(int Id, string Title, IEnumerable<object> Sources, IEnumerable<object> Notes);
public record TitleInput(string? Title);
public record SourceInput(string? Title, string? Text);
public record NoteInput(string? Title, string? Content);
public record AskInput(string? Question);
public record AskResult(string Answer, IEnumerable<string> Citations);

[Route("api/v1/notebooks"), Tags("Sổ tay AI")]
public class NotebooksApiController(NotebookService notebooks) : ApiBase
{
    [HttpGet]
    public async Task<IEnumerable<NotebookDto>> List() => (await notebooks.ListAsync(UserId)).Select(n => new NotebookDto(n.Id, n.Title, n.Sources, n.Notes, n.CreatedAt));

    [HttpGet("{id:int}")]
    public async Task<NotebookDetail> Get(int id)
    {
        var nb = await notebooks.GetAsync(id, UserId);
        return new(nb.Id, nb.Title, nb.Sources.Select(s => new { s.Id, s.Title, Kind = s.Kind.ToString(), Length = s.Content.Length }),
            nb.Notes.Select(n => new { n.Id, n.Title, n.Content }));
    }

    [HttpPost]
    public async Task<ActionResult<NotebookDto>> Create(TitleInput input)
    {
        var nb = await notebooks.CreateAsync(input.Title, UserId);
        return CreatedAtAction(nameof(Get), new { id = nb.Id }, new NotebookDto(nb.Id, nb.Title, 0, 0, nb.CreatedAt));
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id) { await notebooks.DeleteAsync(id, UserId); return NoContent(); }

    [HttpPost("{id:int}/sources")]
    public async Task<IActionResult> AddSource(int id, SourceInput input)
    { await notebooks.AddSourceAsync(id, input.Title, input.Text, NotebookSourceKind.Text, null, UserId); return StatusCode(201); }

    [HttpDelete("{id:int}/sources/{sourceId:int}")]
    public async Task<IActionResult> DeleteSource(int id, int sourceId) { await notebooks.DeleteSourceAsync(id, sourceId, UserId); return NoContent(); }

    [HttpPost("{id:int}/notes")]
    public async Task<IActionResult> AddNote(int id, NoteInput input) { await notebooks.AddNoteAsync(id, input.Title, input.Content, UserId); return StatusCode(201); }

    /// <summary>Hỏi AI, chỉ trả lời dựa trên nguồn của sổ tay, kèm trích dẫn (cần API key Gemini trong trang Tài khoản).</summary>
    [HttpPost("{id:int}/ask")]
    public async Task<AskResult> Ask(int id, AskInput input)
    {
        var a = await notebooks.AskAsync(id, input.Question, UserId, HttpContext.RequestAborted);
        return new(a.Answer, a.Citations.Select(c => c.ExcerptText));
    }
}

// ---------------- Lớp học ----------------
public record ClassroomDto(int Id, string Name, string Role, string? JoinPolicy);
public record ClassroomInput(string? Name, [property: JsonConverter(typeof(JsonStringEnumConverter))] ClassJoinPolicy JoinPolicy = ClassJoinPolicy.Immediate);
public record JoinInput(string? Code);
public record MemberDto(int MemberId, string UserId, string DisplayName, string? Email, DateTime? JoinedAt);

[Route("api/v1/classrooms"), Tags("Lớp học")]
public class ClassroomsApiController(ClassroomService classrooms, AppDbContext db) : ApiBase
{
    /// <summary>Các lớp tôi tham gia (học viên) hoặc dạy (giảng viên chính/phụ).</summary>
    [HttpGet]
    public async Task<IEnumerable<ClassroomDto>> List() =>
        (await classrooms.ListMyClassesAsync(UserId)).Select(m => new ClassroomDto(m.ClassroomId, m.Classroom.Name, m.Role.ToString(),
            m.Role == ClassRole.Student ? null : m.Classroom.JoinPolicy.ToString()));

    /// <summary>Giảng viên tạo lớp; trả về lớp mới kèm mã vào lớp 8 số.</summary>
    [HttpPost]
    public async Task<IActionResult> Create(ClassroomInput input, [FromServices] JoinCodeService codes)
    {
        var room = await classrooms.CreateAsync(input.Name ?? "", input.JoinPolicy, UserId);
        var code = (await codes.GetActiveAsync(JoinCodeTarget.Classroom, room.Id))?.Code;
        return Created($"/api/v1/classrooms/{room.Id}", new { room.Id, room.Name, JoinPolicy = room.JoinPolicy.ToString(), JoinCode = code });
    }

    /// <summary>Học viên vào lớp (hoặc vào bài) bằng mã 8 số.</summary>
    [HttpPost("join")]
    public async Task<IActionResult> Join(JoinInput input)
    {
        var r = await classrooms.JoinByCodeAsync(input.Code, UserId);
        return Ok(new { Outcome = r.Outcome.ToString(), r.ClassroomId, r.AssignmentId });
    }

    /// <summary>Giảng viên xem học viên của lớp: tìm theo tên/email (q, không cần dấu), phân trang.</summary>
    [HttpGet("{id:int}/members")]
    public async Task<PageResult<MemberDto>> Members(int id, string? q, int page = 1, int pageSize = 20)
    {
        await classrooms.EnsureLecturerAsync(id, UserId);
        var rows = await db.ClassMembers.AsNoTracking().Include(m => m.User)
            .Where(m => m.ClassroomId == id && m.Role == ClassRole.Student && m.Status == ClassMemberStatus.Active).ToListAsync();
        return Paged(rows.Where(m => Matches(m.User.DisplayName + " " + m.User.Email, q)).OrderBy(m => m.User.DisplayName)
            .Select(m => new MemberDto(m.Id, m.UserId, m.User.DisplayName, m.User.Email, m.JoinedAt)), page, pageSize);
    }

    /// <summary>Giảng viên xóa học viên khỏi lớp.</summary>
    [HttpDelete("{id:int}/members/{memberId:int}")]
    public async Task<IActionResult> RemoveMember(int id, int memberId)
    {
        await classrooms.EnsureLecturerAsync(id, UserId);
        if (!await db.ClassMembers.AnyAsync(m => m.Id == memberId && m.ClassroomId == id)) return NotFound();
        await classrooms.RemoveMemberAsync(memberId, UserId, confirmed: true);
        return NoContent();
    }
}

// ---------------- Bài giao ----------------
public record AssignmentDto(int Id, int? ClassroomId, string Title, string Mode, string Status, DateTime? OpensAt, DateTime? DueAt, DateTime? TestEndsAt);
public record PracticeInput(int ClassroomId, int QuizId, DateTime? OpensAt, DateTime? DueAt, int? MaxAttempts);
public record GradeDto(string UserId, string DisplayName, string Status, int AttemptsUsed, decimal? Percent);

[Route("api/v1/assignments"), Tags("Bài giao")]
public class AssignmentsApiController(AssignmentService assignments, ClassroomService classrooms, AppDbContext db) : ApiBase
{
    private static AssignmentDto Dto(Assignment a) => new(a.Id, a.ClassroomId, a.Quiz?.Title ?? a.PaperTitle ?? "Thẻ ghi nhớ",
        a.Mode.ToString(), a.Status.ToString(), a.OpensAt, a.DueAt, a.TestEndsAt);

    /// <summary>Không có classroomId: bài được giao cho tôi (học viên). Có classroomId: mọi bài của lớp (giảng viên).</summary>
    [HttpGet]
    public async Task<IEnumerable<AssignmentDto>> List(int? classroomId)
    {
        if (classroomId is not { } id) return (await assignments.ListForLearnerAsync(UserId)).Select(Dto);
        await classrooms.EnsureLecturerAsync(id, UserId);
        var list = await assignments.ListForClassAsync(id);
        var quizIds = list.Where(a => a.QuizId != null).Select(a => a.QuizId!.Value).ToList();
        var titles = await db.Quizzes.AsNoTracking().Where(q => quizIds.Contains(q.Id)).ToDictionaryAsync(q => q.Id, q => q.Title);
        return list.Select(a => Dto(a) with { Title = a.QuizId is { } qid && titles.TryGetValue(qid, out var t) ? t : a.PaperTitle ?? "Thẻ ghi nhớ" });
    }

    [HttpGet("{id:int}")]
    public async Task<AssignmentDto> Get(int id) => Dto(await assignments.GetForLecturerAsync(id, UserId));

    /// <summary>Giảng viên giao bài ôn tập cho lớp (học viên được giao nhận thông báo "Bài mới").</summary>
    [HttpPost]
    public async Task<ActionResult<AssignmentDto>> Create(PracticeInput input)
    {
        var a = await assignments.CreatePracticeAsync(input.ClassroomId, input.QuizId,
            new PracticeSettings(VnTime.FromInput(input.OpensAt), VnTime.FromInput(input.DueAt), input.MaxAttempts ?? 3), UserId);
        return CreatedAtAction(nameof(Get), new { id = a.Id }, Dto(a));
    }

    [HttpPost("{id:int}/close")]
    public async Task<IActionResult> Close(int id) { await assignments.CloseNowAsync(id, UserId); return NoContent(); }

    /// <summary>Bảng điểm của bài (giảng viên).</summary>
    [HttpGet("{id:int}/gradebook")]
    public async Task<IEnumerable<GradeDto>> Gradebook(int id, [FromServices] GradebookService gradebook) =>
        (await gradebook.GetReportAsync(id, UserId)).Rows.Select(r => new GradeDto(r.UserId, r.DisplayName, r.Status.ToString(), r.AttemptsUsed,
            r.Score is { Max: > 0 } s ? Math.Round(s.Raw * 100 / s.Max, 1) : null));
}

// ---------------- Xếp hạng, thống kê ----------------
[Route("api/v1/rankings"), Tags("Xếp hạng")]
public class RankingsApiController(RankingService ranking) : ApiBase
{
    /// <summary>Xếp hạng lớp: giảng viên thấy cả bảng, học viên thấy top 10 + hạng của mình. Mỗi người một hạng.</summary>
    [HttpGet("classrooms/{id:int}")]
    public Task<Leaderboard> Classroom(int id) => ranking.ForClassAsync(id, UserId);

    [HttpGet("assignments/{id:int}")]
    public Task<Leaderboard> Assignment(int id) => ranking.ForAssignmentAsync(id, UserId);
}

[Route("api/v1/stats"), Tags("Thống kê")]
public class StatsApiController : ApiBase
{
    /// <summary>Tổng quan học tập: điểm thành thạo, số thẻ ôn hôm nay, chuỗi ngày học, độ thành thạo theo bộ học.</summary>
    [HttpGet("overview")]
    public Task<OverviewPage> Overview([FromServices] OverviewService overview) => overview.GetAsync(UserId);

    /// <summary>Điểm yếu theo lịch sử làm bài.</summary>
    [HttpGet("weak-areas")]
    public Task<WeakAreaPage> WeakAreas([FromServices] WeakAreaService weak) => weak.GetAsync(UserId);
}

// ---------------- Thông báo ----------------
public record NotificationDto(long Id, string Type, string Text, string Url, DateTime CreatedAt, bool Read);

[Route("api/v1/notifications"), Tags("Thông báo")]
public class NotificationsApiController(NotificationService notices) : ApiBase
{
    [HttpGet]
    public async Task<object> List(int page = 1)
    {
        var p = await notices.ListAsync(UserId, page);
        return new { Items = p.Items.Select(n => { var x = NotificationService.Payload(n); return new NotificationDto(n.Id, n.Type.ToString(), x.Text, x.Url, n.CreatedAt, n.ReadAt != null); }), p.Page, p.HasNext };
    }

    [HttpGet("unread-count")]
    public async Task<object> UnreadCount() => new { Unread = await notices.UnreadAsync(UserId) };

    [HttpPost("{id:long}/read")]
    public async Task<IActionResult> Read(long id) { await notices.MarkReadAsync(id, UserId); return NoContent(); }

    [HttpPost("read-all")]
    public async Task<IActionResult> ReadAll() { await notices.ReadAllAsync(UserId); return NoContent(); }
}

// ---------------- Quản trị ----------------
public record AdminUserDto(string Id, string DisplayName, string? Email, DateTime CreatedAt, bool IsAdmin, bool Locked);
public record LockInput(string? Reason, DateTime? EndsAt);

// Chỉ quản trị viên (policy SystemAdmin); AdminTwoFactorMiddleware còn chặn khi quản trị viên chưa bật xác thực 2 lớp.
[Route("api/v1/admin/users"), Tags("Quản trị"), Authorize(Policy = "SystemAdmin")]
public class AdminUsersApiController(AdminService admin, AccountLockService locks) : ApiBase
{
    /// <summary>Danh sách người dùng: tìm theo tên/email (q), phân trang (20 người/trang).</summary>
    [HttpGet]
    public async Task<object> List(string? q, int page = 1)
    {
        var p = await admin.UsersAsync(UserId, q, page);
        return new { Items = p.Rows.Select(r => new AdminUserDto(r.User.Id, r.User.DisplayName, r.User.Email, r.User.CreatedAt, r.User.IsSystemAdmin, r.Lock != null)),
            p.Page, p.Total, p.Stats };
    }

    [HttpPost("{id}/lock")]
    public async Task<IActionResult> Lock(string id, LockInput input) { await locks.LockAsync(id, AccountLockKind.Violation, input.Reason, input.EndsAt, UserId); return NoContent(); }

    [HttpPost("{id}/unlock")]
    public async Task<IActionResult> Unlock(string id) { await locks.UnlockAsync(id, UserId); return NoContent(); }
}
