namespace GoJapanBE.Constants;

public static class QuizTypes
{
    public const string MultipleChoice = "MultipleChoice";
    public const string Listening = "Listening";
    public const string ReadingWriting = "ReadingWriting";

    public static readonly HashSet<string> All =
    [
        MultipleChoice,
        Listening,
        ReadingWriting
    ];
}

public static class QuizAttemptStatuses
{
    public const string InProgress = "InProgress";
    public const string Submitted = "Submitted";
    public const string TimedOut = "TimedOut";
}
