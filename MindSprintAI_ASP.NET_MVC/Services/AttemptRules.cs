using MindSprintAI_ASP.NET_MVC.Data.Entities;
using MindSprintAI_ASP.NET_MVC.Data;
using Microsoft.EntityFrameworkCore;

namespace MindSprintAI_ASP.NET_MVC.Services;

public static class AttemptRules
{
    internal static async Task FinalizeEndedAsync(AppDbContext db, CancellationToken cancellationToken)
    {
        var ended = db.ChangeTracker.Entries<Attempt>().Where(e => e.State == EntityState.Modified
            && e.Property(x => x.Status).IsModified && !IsOpen(e.Entity)).Select(e => e.Entity).ToList();
        foreach (var attempt in ended)
        {
            var action = attempt.EndReason switch
            {
                AttemptEndReason.DueDate => AuditAction.AttemptTimedOut,
                AttemptEndReason.ScreenLeaveLimit => AuditAction.AttemptScreenSubmitted,
                AttemptEndReason.Submitted => AuditAction.AttemptSubmitted,
                AttemptEndReason.FinishedAfterMastery => AuditAction.AttemptCompleted,
                _ => AuditAction.AttemptStopped
            };
            if (attempt.Status == AttemptStatus.Ended) db.Audit?.Add(action, "Attempt", attempt.Id);
            await db.Entry(attempt).Collection(a => a.DeviceChanges).LoadAsync(cancellationToken);
            await db.Entry(attempt).Collection(a => a.ScreenLeaves).LoadAsync(cancellationToken);
            var at = attempt.EndedAt ?? attempt.CancelledAt ?? DateTime.UtcNow;
            foreach (var request in attempt.DeviceChanges.Where(r => r.Status == DeviceChangeStatus.Pending))
            { request.Status = DeviceChangeStatus.Cancelled; request.DecidedAt = at; }
            ScreenMonitoringRules.CloseAll(attempt, at);
        }
    }
    public static readonly TimeSpan PauseAfter = TimeSpan.FromSeconds(30);

    public static bool IsOpen(Attempt a) => a.Status is AttemptStatus.InProgress or AttemptStatus.Paused;

    internal static void RecordAnswer(Attempt a, AttemptQuestion q, AnswerSubmission submission, DateTime now)
    {
        foreach (var old in q.Submissions) old.IsFinal = false;
        q.Submissions.Add(submission);
        q.AnswerCount++;
        q.DraftJson = null;
        q.DraftSavedAt = null;
        if (a.Participant.Assignment.Mode == AssignmentMode.Test || submission.IsFirstAnswer) q.FirstScore = submission.Score;
        q.LatestScore = submission.Score;
        RegradeRules.Recompute(a);
        MasteryRules.Record(a, q, submission.IsCorrect, now);
    }

    public static bool AwaitsScores(Attempt a) => a.Participant.Assignment.Mode == AssignmentMode.Test
        && a.Participant.Assignment.ScoresPublishedAt == null && a.MaxScore > 0;

    public static AttemptStatus DisplayStatus(Attempt a, DateTime now) =>
        a.Status == AttemptStatus.InProgress && a.DisconnectedAt < now - PauseAfter
            ? AttemptStatus.Paused
            : a.Status;

    public static void End(Attempt a, Participant p, AttemptEndReason reason, DateTime at)
    {
        if (!IsOpen(a)) return;
        QuestionTimerRules.Expire(a, at);
        a.Status = AttemptStatus.Ended;
        a.EndReason = reason;
        a.EndedAt = at;
        ScreenMonitoringRules.CloseAll(a, at);
        foreach (var request in a.DeviceChanges.Where(r => r.Status == DeviceChangeStatus.Pending))
        { request.Status = DeviceChangeStatus.Cancelled; request.DecidedAt = at; }
        if (p.Assignment.Mode == AssignmentMode.Test) GradeUnconfirmedDrafts(a, reason == AttemptEndReason.Submitted);
        RegradeRules.Recompute(a);
        foreach (var q in a.Questions) QuestionTimerRules.Stop(q, at);
        if (a.Kind == AttemptKind.SelfReview) return;
        if (!CardCompletion.HasCards(p.Assignment))
            p.CompletionStatus = AwaitsScores(a)
                ? CompletionStatus.SubmittedAwaitingScore : CompletionStatus.Completed;
        RefreshCompletionLabels(p, a);
    }

    internal static void RefreshCompletionLabels(Participant p, Attempt? current = null)
    {
        var attempts = current == null ? p.Attempts : p.Attempts.Append(current);
        var latest = attempts.Where(a => a.Status != AttemptStatus.Cancelled && a.Kind != AttemptKind.SelfReview)
            .OrderByDescending(a => a.AttemptNumber).FirstOrDefault();
        p.CompletionLabels &= ~(CompletionLabels.Expired | CompletionLabels.ClosedByLecturer | CompletionLabels.HiddenByAdmin | CompletionLabels.MissingRequiredSurvey | CompletionLabels.RemovedFromClass | CompletionLabels.StoppedByLock);
        if (latest?.Status == AttemptStatus.Ended && SurveyRules.MissingRequired(latest).Count > 0)
            p.CompletionLabels |= CompletionLabels.MissingRequiredSurvey;
        p.CompletionLabels |= latest?.EndReason switch
        {
            AttemptEndReason.DueDate => CompletionLabels.Expired,
            AttemptEndReason.ClosedByLecturer => CompletionLabels.ClosedByLecturer,
            AttemptEndReason.HiddenByAdmin => CompletionLabels.HiddenByAdmin,
            AttemptEndReason.RemovedFromClass => CompletionLabels.RemovedFromClass,
            AttemptEndReason.AccountLocked => CompletionLabels.StoppedByLock,
            _ => CompletionLabels.None
        };
    }

    public static bool ExpireIfDue(Attempt a, Participant p, DateTime now)
    {
        QuestionTimerRules.Expire(a, now);
        if (!IsOpen(a) || a.DeadlineAt == null || a.DeadlineAt > now) return false;
        End(a, p, AttemptEndReason.DueDate, a.DeadlineAt.Value);
        return true;
    }

    public static DateTime? DeadlineFor(Assignment assignment, Participant p) =>
        (assignment.Mode == AssignmentMode.Test ? assignment.TestEndsAt : assignment.DueAt)?.AddMinutes(p.ExtraMinutes);

    private static void GradeUnconfirmedDrafts(Attempt a, bool lockedOnly = false)
    {
        foreach (var q in a.Questions.Where(q => q.AnswerCount == 0 && q.DraftJson != null
            && (!lockedOnly || q.State == AttemptQuestionState.LockedTimeout)))
        {
            var snapshot = QuestionSnapshot.FromJson(q.SnapshotJson);
            IQuestionGrader? grader = snapshot.Type switch
            {
                QuestionType.MultipleChoice => new ChoiceGrader(),
                QuestionType.TextInput => new TextInputGrader(),
                QuestionType.NumberInput => new NumberInputGrader(),
                QuestionType.SurveyMultiple or QuestionType.SurveyText => new SurveyGrader(),
                _ => null
            };
            if (grader == null) continue;
            GradeResult grade;
            try { grade = grader.Grade(snapshot, q.DraftJson!); }
            catch (BusinessException) { continue; }
            q.Submissions.Add(new AnswerSubmission
            {
                ClientRequestId = Guid.NewGuid(), PayloadJson = q.DraftJson!, IsCorrect = grade.IsCorrect,
                Score = grade.Score, IsFirstAnswer = true, IsFinal = true, SubmittedAt = a.EndedAt!.Value
            });
            if (q.State != AttemptQuestionState.LockedTimeout) q.State = AttemptQuestionState.Answered;
            q.AnswerCount = 1;
            q.FirstScore = q.LatestScore = grade.Score;
        }
    }
}
