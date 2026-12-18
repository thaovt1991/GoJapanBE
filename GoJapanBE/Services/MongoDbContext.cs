using GoJapanBE.Configuration;
using GoJapanBE.Models;
using MongoDB.Driver;

namespace GoJapanBE.Services;

public interface IMongoDbContext
{
    IMongoCollection<User> Users { get; }
    IMongoCollection<Course> Courses { get; }
    IMongoCollection<ChatMessage> ChatMessages { get; }
    IMongoCollection<CourseFile> CourseFiles { get; }
    IMongoCollection<LearningProgress> LearningProgresses { get; }
    IMongoCollection<CourseRegistration> CourseRegistrations { get; }
    IMongoCollection<Quiz> Quizzes { get; }
    IMongoCollection<QuizAttempt> QuizAttempts { get; }
    IMongoCollection<KnowledgePost> KnowledgePosts { get; }
    IMongoCollection<KnowledgeComment> KnowledgeComments { get; }
    IMongoCollection<LiveSession> LiveSessions { get; }
    IMongoCollection<ListeningExercise> ListeningExercises { get; }
    IMongoCollection<KanjiItem> KanjiItems { get; }
    IMongoCollection<StudyArticle> ReadingLessons { get; }
    IMongoCollection<StudyArticle> GrammarLessons { get; }
    IMongoCollection<StudyArticle> KanjiExercises { get; }
    IMongoCollection<PracticeSubmission> PracticeSubmissions { get; }
    IEnumerable<IMongoCollection<StudyArticle>> StudyArticleCollections { get; }
}

public class MongoDbContext : IMongoDbContext
{
    public MongoDbContext(MongoDbSettings settings)
    {
        var client = new MongoClient(settings.ConnectionString);
        var database = client.GetDatabase(settings.DatabaseName);
        Users = database.GetCollection<User>("users");
        Courses = database.GetCollection<Course>("courses");
        ChatMessages = database.GetCollection<ChatMessage>("ChatMessages");
        CourseFiles = database.GetCollection<CourseFile>("courseFiles");
        LearningProgresses = database.GetCollection<LearningProgress>("LearningProgresses");
        CourseRegistrations = database.GetCollection<CourseRegistration>("CourseRegistrations");
        Quizzes = database.GetCollection<Quiz>("Quizzes");
        QuizAttempts = database.GetCollection<QuizAttempt>("QuizAttempts");
        KnowledgePosts = database.GetCollection<KnowledgePost>("KnowledgePosts");
        KnowledgeComments = database.GetCollection<KnowledgeComment>("KnowledgeComments");
        LiveSessions = database.GetCollection<LiveSession>("LiveSessions");
        ListeningExercises = database.GetCollection<ListeningExercise>("ListeningExercises");
        KanjiItems = database.GetCollection<KanjiItem>("KanjiItems");
        ReadingLessons = database.GetCollection<StudyArticle>("ReadingLessons");
        GrammarLessons = database.GetCollection<StudyArticle>("GrammarLessons");
        KanjiExercises = database.GetCollection<StudyArticle>("KanjiExercises");
        PracticeSubmissions = database.GetCollection<PracticeSubmission>("PracticeSubmissions");

        // ── Unique index trên CourseId — đảm bảo mã khóa học Admin nhập không trùng ──
        var courseIdIndex = new CreateIndexModel<Course>(
            Builders<Course>.IndexKeys.Ascending(c => c.CourseId),
            new CreateIndexOptions { Unique = true, Sparse = true });

        Courses.Indexes.CreateOne(courseIdIndex);

        // ── Unique compound index: mỗi học viên chỉ có 1 bản ghi tiến độ / khóa học ──
        var progressIndex = new CreateIndexModel<LearningProgress>(
            Builders<LearningProgress>.IndexKeys
                .Ascending(p => p.UserId)
                .Ascending(p => p.CourseId),
            new CreateIndexOptions { Unique = true });

        LearningProgresses.Indexes.CreateOne(progressIndex);

        // ── Index tra cứu đơn đăng ký theo học viên + khóa học ──
        var registrationIndex = new CreateIndexModel<CourseRegistration>(
            Builders<CourseRegistration>.IndexKeys
                .Ascending(r => r.UserId)
                .Ascending(r => r.CourseId)
                .Ascending(r => r.Status));

        CourseRegistrations.Indexes.CreateOne(registrationIndex);

        // ── Index tra cứu file theo đối tượng gắn kèm ──
        var fileObjectIndex = new CreateIndexModel<CourseFile>(
            Builders<CourseFile>.IndexKeys
                .Ascending(f => f.ObjectType)
                .Ascending(f => f.ObjectId));

        CourseFiles.Indexes.CreateOne(fileObjectIndex);

        var quizCourseIndex = new CreateIndexModel<Quiz>(
            Builders<Quiz>.IndexKeys
                .Ascending(q => q.CourseId)
                .Ascending(q => q.Order));

        Quizzes.Indexes.CreateOne(quizCourseIndex);

        var attemptIndex = new CreateIndexModel<QuizAttempt>(
            Builders<QuizAttempt>.IndexKeys
                .Ascending(a => a.UserId)
                .Ascending(a => a.QuizId)
                .Ascending(a => a.StartedAt));

        QuizAttempts.Indexes.CreateOne(attemptIndex);

        // ── Kiến thức Nhật Bản: sắp xếp bài theo ngày tạo, bình luận theo bài ──
        KnowledgePosts.Indexes.CreateOne(new CreateIndexModel<KnowledgePost>(
            Builders<KnowledgePost>.IndexKeys.Descending(p => p.CreatedAt)));

        KnowledgeComments.Indexes.CreateOne(new CreateIndexModel<KnowledgeComment>(
            Builders<KnowledgeComment>.IndexKeys
                .Ascending(c => c.PostId)
                .Ascending(c => c.CreatedAt)));

        // ── Lịch học live: tra cứu theo khóa + thời gian, và theo học viên đã đăng ký ──
        LiveSessions.Indexes.CreateOne(new CreateIndexModel<LiveSession>(
            Builders<LiveSession>.IndexKeys
                .Ascending(s => s.CourseId)
                .Ascending(s => s.StartAt)));

        LiveSessions.Indexes.CreateOne(new CreateIndexModel<LiveSession>(
            Builders<LiveSession>.IndexKeys.Ascending("Attendees.UserId")));

        // ── Luyện nghe / Kanji: liệt kê theo khóa học + thứ tự ──
        ListeningExercises.Indexes.CreateOne(new CreateIndexModel<ListeningExercise>(
            Builders<ListeningExercise>.IndexKeys
                .Ascending(x => x.CourseId)
                .Ascending(x => x.Order)));

        KanjiItems.Indexes.CreateOne(new CreateIndexModel<KanjiItem>(
            Builders<KanjiItem>.IndexKeys
                .Ascending(x => x.CourseId)
                .Ascending(x => x.Order)));

        // ── Đọc hiểu / Ngữ pháp / Bài tập Kanji: liệt kê theo khóa học + thứ tự ──
        foreach (var articles in new[] { ReadingLessons, GrammarLessons, KanjiExercises })
        {
            articles.Indexes.CreateOne(new CreateIndexModel<StudyArticle>(
                Builders<StudyArticle>.IndexKeys
                    .Ascending(x => x.CourseId)
                    .Ascending(x => x.Order)));
        }

        // ── Bài tập đã nộp: học viên xem bài của mình, giáo viên lọc theo khóa ──
        PracticeSubmissions.Indexes.CreateOne(new CreateIndexModel<PracticeSubmission>(
            Builders<PracticeSubmission>.IndexKeys
                .Ascending(x => x.CourseId)
                .Ascending(x => x.UserId)
                .Descending(x => x.StartedAt)));
        PracticeSubmissions.Indexes.CreateOne(new CreateIndexModel<PracticeSubmission>(
            Builders<PracticeSubmission>.IndexKeys
                .Ascending(x => x.CourseId)
                .Descending(x => x.SubmittedAt)));
    }

    /// <summary>Các collection dùng model StudyArticle (nội dung HTML có thể chứa ảnh).</summary>
    public IEnumerable<IMongoCollection<StudyArticle>> StudyArticleCollections => [ReadingLessons, GrammarLessons, KanjiExercises];

    public IMongoCollection<User> Users { get; }
    public IMongoCollection<Course> Courses { get; }
    public IMongoCollection<ChatMessage> ChatMessages { get; }
    public IMongoCollection<CourseFile> CourseFiles { get; }
    public IMongoCollection<LearningProgress> LearningProgresses { get; }
    public IMongoCollection<CourseRegistration> CourseRegistrations { get; }
    public IMongoCollection<Quiz> Quizzes { get; }
    public IMongoCollection<QuizAttempt> QuizAttempts { get; }
    public IMongoCollection<KnowledgePost> KnowledgePosts { get; }
    public IMongoCollection<KnowledgeComment> KnowledgeComments { get; }
    public IMongoCollection<LiveSession> LiveSessions { get; }
    public IMongoCollection<ListeningExercise> ListeningExercises { get; }
    public IMongoCollection<KanjiItem> KanjiItems { get; }
    public IMongoCollection<StudyArticle> ReadingLessons { get; }
    public IMongoCollection<StudyArticle> GrammarLessons { get; }
    public IMongoCollection<StudyArticle> KanjiExercises { get; }
    public IMongoCollection<PracticeSubmission> PracticeSubmissions { get; }
}
