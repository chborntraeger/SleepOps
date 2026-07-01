using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;
using SleepOps.Models;

namespace SleepOps.Services;

public sealed class BookingRepository
{
    private readonly string _connectionString;

    public BookingRepository(IOptions<SleepOpsOptions> options, IWebHostEnvironment environment)
    {
        var configuredPath = options.Value.DatabasePath;
        var databasePath = Path.IsPathRooted(configuredPath)
            ? configuredPath
            : Path.Combine(environment.ContentRootPath, configuredPath);

        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath
        }.ToString();
    }

    public async Task InitializeAsync()
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync();

        var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS booking_requests (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                arrival_date TEXT NOT NULL,
                departure_date TEXT NOT NULL,
                guest_count INTEGER NOT NULL,
                breakfast_included INTEGER NOT NULL,
                comment TEXT NULL,
                status TEXT NOT NULL,
                created_at TEXT NOT NULL,
                user_id INTEGER NULL,
                has_conflict INTEGER NOT NULL DEFAULT 0
            );
            """;

        await command.ExecuteNonQueryAsync();
        await EnsureUserIdColumnAsync(connection);
        await EnsureHasConflictColumnAsync(connection);
    }

    public async Task<int> CreateAsync(BookingRequest request)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync();

        var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO booking_requests
                (arrival_date, departure_date, guest_count, breakfast_included, comment, status, created_at, user_id, has_conflict)
            VALUES
                ($arrival_date, $departure_date, $guest_count, $breakfast_included, $comment, $status, $created_at, $user_id, $has_conflict);
            SELECT last_insert_rowid();
            """;
        AddRequestParameters(command, request);

        var result = await command.ExecuteScalarAsync();
        return Convert.ToInt32(result);
    }

    public async Task<BookingRequest?> GetByIdAsync(int id)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync();

        var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, user_id, arrival_date, departure_date, guest_count, breakfast_included, comment, status, created_at, has_conflict
            FROM booking_requests
            WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$id", id);

        await using var reader = await command.ExecuteReaderAsync();
        return await reader.ReadAsync() ? ReadBooking(reader) : null;
    }

    public async Task<IReadOnlyList<BookingRequest>> GetAllAsync()
    {
        var requests = new List<BookingRequest>();

        await using var connection = CreateConnection();
        await connection.OpenAsync();

        var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, user_id, arrival_date, departure_date, guest_count, breakfast_included, comment, status, created_at, has_conflict
            FROM booking_requests
            ORDER BY arrival_date ASC, created_at DESC;
            """;

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            requests.Add(ReadBooking(reader));
        }

        return requests;
    }

    public async Task<IReadOnlyList<BookingRequest>> GetByUserIdAsync(int userId)
    {
        var requests = new List<BookingRequest>();

        await using var connection = CreateConnection();
        await connection.OpenAsync();

        var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, user_id, arrival_date, departure_date, guest_count, breakfast_included, comment, status, created_at, has_conflict
            FROM booking_requests
            WHERE user_id = $user_id
            ORDER BY arrival_date DESC, created_at DESC;
            """;
        command.Parameters.AddWithValue("$user_id", userId);

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            requests.Add(ReadBooking(reader));
        }

        return requests;
    }

    public async Task<IReadOnlyList<BookingRequest>> FindOverlappingAsync(DateOnly arrivalDate, DateOnly departureDate, int? excludeId = null)
    {
        var requests = new List<BookingRequest>();

        await using var connection = CreateConnection();
        await connection.OpenAsync();

        var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, user_id, arrival_date, departure_date, guest_count, breakfast_included, comment, status, created_at, has_conflict
            FROM booking_requests
            WHERE arrival_date < $departure_date
              AND departure_date > $arrival_date
              AND status != $rejected_status
              AND ($exclude_id IS NULL OR id != $exclude_id)
            ORDER BY arrival_date ASC, created_at DESC;
            """;
        command.Parameters.AddWithValue("$arrival_date", arrivalDate.ToString("O"));
        command.Parameters.AddWithValue("$departure_date", departureDate.ToString("O"));
        command.Parameters.AddWithValue("$rejected_status", BookingStatus.Rejected.ToString());
        command.Parameters.AddWithValue("$exclude_id", excludeId.HasValue ? excludeId.Value : (object)DBNull.Value);

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            requests.Add(ReadBooking(reader));
        }

        return requests;
    }

    public async Task UpdateStatusAsync(int id, BookingStatus status)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync();

        var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE booking_requests
            SET status = $status
            WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$status", status.ToString());

        await command.ExecuteNonQueryAsync();
    }

    public async Task UpdateAsync(BookingRequest request)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync();

        var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE booking_requests
            SET arrival_date = $arrival_date,
                departure_date = $departure_date,
                guest_count = $guest_count,
                breakfast_included = $breakfast_included,
                comment = $comment,
                status = $status,
                user_id = $user_id,
                has_conflict = $has_conflict
            WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$id", request.Id);
        AddRequestParameters(command, request);

        await command.ExecuteNonQueryAsync();
    }

    public async Task DeleteAsync(int id)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync();

        var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM booking_requests WHERE id = $id;";
        command.Parameters.AddWithValue("$id", id);

        await command.ExecuteNonQueryAsync();
    }

    private SqliteConnection CreateConnection()
    {
        return new SqliteConnection(_connectionString);
    }

    private static async Task EnsureUserIdColumnAsync(SqliteConnection connection)
    {
        var columnsCommand = connection.CreateCommand();
        columnsCommand.CommandText = "PRAGMA table_info(booking_requests);";

        await using var reader = await columnsCommand.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            if (string.Equals(reader.GetString(1), "user_id", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
        }

        var alterCommand = connection.CreateCommand();
        alterCommand.CommandText = "ALTER TABLE booking_requests ADD COLUMN user_id INTEGER NULL;";
        await alterCommand.ExecuteNonQueryAsync();
    }

    private static async Task EnsureHasConflictColumnAsync(SqliteConnection connection)
    {
        var columnsCommand = connection.CreateCommand();
        columnsCommand.CommandText = "PRAGMA table_info(booking_requests);";

        await using var reader = await columnsCommand.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            if (string.Equals(reader.GetString(1), "has_conflict", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
        }

        var alterCommand = connection.CreateCommand();
        alterCommand.CommandText = "ALTER TABLE booking_requests ADD COLUMN has_conflict INTEGER NOT NULL DEFAULT 0;";
        await alterCommand.ExecuteNonQueryAsync();
    }

    private static void AddRequestParameters(SqliteCommand command, BookingRequest request)
    {
        command.Parameters.AddWithValue("$arrival_date", request.ArrivalDate.ToString("O"));
        command.Parameters.AddWithValue("$departure_date", request.DepartureDate.ToString("O"));
        command.Parameters.AddWithValue("$guest_count", request.GuestCount);
        command.Parameters.AddWithValue("$breakfast_included", request.BreakfastIncluded ? 1 : 0);
        command.Parameters.AddWithValue("$comment", string.IsNullOrWhiteSpace(request.Comment) ? DBNull.Value : request.Comment.Trim());
        command.Parameters.AddWithValue("$status", request.Status.ToString());
        command.Parameters.AddWithValue("$created_at", request.CreatedAt.ToString("O"));
        command.Parameters.AddWithValue("$user_id", request.UserId.HasValue ? request.UserId.Value : (object)DBNull.Value);
        command.Parameters.AddWithValue("$has_conflict", request.HasConflict ? 1 : 0);
    }

    private static BookingRequest ReadBooking(SqliteDataReader reader)
    {
        return new BookingRequest
        {
            Id = reader.GetInt32(0),
            UserId = reader.IsDBNull(1) ? null : reader.GetInt32(1),
            ArrivalDate = DateOnly.Parse(reader.GetString(2)),
            DepartureDate = DateOnly.Parse(reader.GetString(3)),
            GuestCount = reader.GetInt32(4),
            BreakfastIncluded = reader.GetInt32(5) == 1,
            Comment = reader.IsDBNull(6) ? null : reader.GetString(6),
            Status = Enum.Parse<BookingStatus>(reader.GetString(7)),
            CreatedAt = DateTimeOffset.Parse(reader.GetString(8)),
            HasConflict = reader.GetInt32(9) == 1
        };
    }
}
