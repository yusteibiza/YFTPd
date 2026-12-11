namespace YFTPd.Core.Validation;

public sealed record ValidationIssue(string Field, string Message, bool IsWarning = false);

public sealed class ValidationResult
{
    public List<ValidationIssue> Issues { get; } = new();

    public bool HasErrors => Issues.Any(i => !i.IsWarning);

    public bool HasWarnings => Issues.Any(i => i.IsWarning);

    public void Error(string field, string message) => Issues.Add(new ValidationIssue(field, message));

    public void Warning(string field, string message) => Issues.Add(new ValidationIssue(field, message, true));

    public string ToDisplayText()
    {
        return string.Join(Environment.NewLine, Issues.Select(i => (i.IsWarning ? "• " : "✕ ") + i.Message));
    }
}
