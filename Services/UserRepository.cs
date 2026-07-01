using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;
using SleepOps.Models;

namespace SleepOps.Services;

public sealed class UserRepository
{
    private readonly string _connectionString;
    private readonly PasswordHasher _passwordHasher;
    private readonly AdminUserOptions _adminOptions;

    public UserRepository(
        IOptions<SleepOpsOptions> options,
        IOptions<AdminUserOptions> adminOptions,
        IWebHostEnvironment environment,
        PasswordHasher passwordHasher)
    {
        var configuredPath = options.Value.DatabasePath;
        var databasePath = Path.IsPathRooted(configuredPath)
            ? configuredPath
            : Path.Combine(environment.ContentRootPath, configuredPath);

        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath
        }.ToString();
        _passwordHasher = passwordHasher;
        _adminOptions = adminOptions.Value;
    }

    public async Task InitializeAsync()
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync();

        var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS app_users (
                id INTEGER PRIMARY KEY AUTOINCREMENT,
                email TEXT NOT NULL UNIQUE COLLATE NOCASE,
                password_hash TEXT NOT NULL,
                role TEXT NOT NULL,
                created_at TEXT NOT NULL
            );
            """;
        await command.ExecuteNonQueryAsync();

        await EnsureDefaultAdminAsync(connection);
    }

    public async Task<AppUser?> FindByEmailAsync(string email)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync();

        var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, email, password_hash, role, created_at
            FROM app_users
            WHERE email = $email;
            """;
        command.Parameters.AddWithValue("$email", NormalizeEmail(email));

        await using var reader = await command.ExecuteReaderAsync();
        return await reader.ReadAsync() ? ReadUser(reader) : null;
    }

    public async Task<AppUser?> FindByIdAsync(int id)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync();

        var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, email, password_hash, role, created_at
            FROM app_users
            WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$id", id);

        await using var reader = await command.ExecuteReaderAsync();
        return await reader.ReadAsync() ? ReadUser(reader) : null;
    }

    public async Task<IReadOnlyList<AppUser>> GetAllAsync()
    {
        var users = new List<AppUser>();

        await using var connection = CreateConnection();
        await connection.OpenAsync();

        var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, email, password_hash, role, created_at
            FROM app_users
            ORDER BY role ASC, email ASC;
            """;

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            users.Add(ReadUser(reader));
        }

        return users;
    }

    public async Task<IReadOnlyList<AppUser>> GetAdminsAsync()
    {
        var admins = new List<AppUser>();

        await using var connection = CreateConnection();
        await connection.OpenAsync();

        var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, email, password_hash, role, created_at
            FROM app_users
            WHERE role = $role
            ORDER BY email ASC;
            """;
        command.Parameters.AddWithValue("$role", UserRole.Admin.ToString());

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            admins.Add(ReadUser(reader));
        }

        return admins;
    }

    public async Task<AppUser> CreateAsync(string email, string password, UserRole role)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync();

        var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO app_users (email, password_hash, role, created_at)
            VALUES ($email, $password_hash, $role, $created_at);
            SELECT id, email, password_hash, role, created_at
            FROM app_users
            WHERE id = last_insert_rowid();
            """;
        command.Parameters.AddWithValue("$email", NormalizeEmail(email));
        command.Parameters.AddWithValue("$password_hash", _passwordHasher.Hash(password));
        command.Parameters.AddWithValue("$role", role.ToString());
        command.Parameters.AddWithValue("$created_at", DateTimeOffset.UtcNow.ToString("O"));

        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            throw new InvalidOperationException("User creation failed.");
        }

        return ReadUser(reader);
    }

    public async Task SetPasswordAsync(int id, string password)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync();

        var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE app_users
            SET password_hash = $password_hash
            WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$password_hash", _passwordHasher.Hash(password));

        await command.ExecuteNonQueryAsync();
    }

    public async Task DeleteAsync(int id)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync();

        var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM app_users WHERE id = $id;";
        command.Parameters.AddWithValue("$id", id);

        await command.ExecuteNonQueryAsync();
    }

    private async Task EnsureDefaultAdminAsync(SqliteConnection connection)
    {
        var email = NormalizeEmail(_adminOptions.Email);
        var existsCommand = connection.CreateCommand();
        existsCommand.CommandText = "SELECT COUNT(*) FROM app_users WHERE email = $email;";
        existsCommand.Parameters.AddWithValue("$email", email);

        var exists = Convert.ToInt32(await existsCommand.ExecuteScalarAsync()) > 0;
        if (exists)
        {
            return;
        }

        var insertCommand = connection.CreateCommand();
        insertCommand.CommandText = """
            INSERT INTO app_users (email, password_hash, role, created_at)
            VALUES ($email, $password_hash, $role, $created_at);
            """;
        insertCommand.Parameters.AddWithValue("$email", email);
        insertCommand.Parameters.AddWithValue("$password_hash", _passwordHasher.Hash(_adminOptions.Password));
        insertCommand.Parameters.AddWithValue("$role", UserRole.Admin.ToString());
        insertCommand.Parameters.AddWithValue("$created_at", DateTimeOffset.UtcNow.ToString("O"));

        await insertCommand.ExecuteNonQueryAsync();
    }

    private SqliteConnection CreateConnection()
    {
        return new SqliteConnection(_connectionString);
    }

    private static string NormalizeEmail(string email)
    {
        return email.Trim().ToLowerInvariant();
    }

    private static AppUser ReadUser(SqliteDataReader reader)
    {
        return new AppUser
        {
            Id = reader.GetInt32(0),
            Email = reader.GetString(1),
            PasswordHash = reader.GetString(2),
            Role = Enum.Parse<UserRole>(reader.GetString(3)),
            CreatedAt = DateTimeOffset.Parse(reader.GetString(4))
        };
    }
}
