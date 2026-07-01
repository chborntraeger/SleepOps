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
                created_at TEXT NOT NULL,
                must_change_password INTEGER NOT NULL DEFAULT 0,
                password_reset_token_hash TEXT NULL,
                password_reset_token_expires_at TEXT NULL
            );
            """;
        await command.ExecuteNonQueryAsync();
        await EnsureUserColumnsAsync(connection);

        await EnsureDefaultAdminAsync(connection);
    }

    public async Task<AppUser?> FindByEmailAsync(string email)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync();

        var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, email, password_hash, role, created_at, must_change_password, password_reset_token_hash, password_reset_token_expires_at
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
            SELECT id, email, password_hash, role, created_at, must_change_password, password_reset_token_hash, password_reset_token_expires_at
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
            SELECT id, email, password_hash, role, created_at, must_change_password, password_reset_token_hash, password_reset_token_expires_at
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
            SELECT id, email, password_hash, role, created_at, must_change_password, password_reset_token_hash, password_reset_token_expires_at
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

    public async Task<AppUser> CreateAsync(string email, string password, UserRole role, bool mustChangePassword = true)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync();

        var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO app_users (email, password_hash, role, created_at, must_change_password)
            VALUES ($email, $password_hash, $role, $created_at, $must_change_password);
            SELECT id, email, password_hash, role, created_at, must_change_password, password_reset_token_hash, password_reset_token_expires_at
            FROM app_users
            WHERE id = last_insert_rowid();
            """;
        command.Parameters.AddWithValue("$email", NormalizeEmail(email));
        command.Parameters.AddWithValue("$password_hash", _passwordHasher.Hash(password));
        command.Parameters.AddWithValue("$role", role.ToString());
        command.Parameters.AddWithValue("$created_at", DateTimeOffset.UtcNow.ToString("O"));
        command.Parameters.AddWithValue("$must_change_password", mustChangePassword ? 1 : 0);

        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync())
        {
            throw new InvalidOperationException("User creation failed.");
        }

        return ReadUser(reader);
    }

    public async Task SetPasswordAsync(int id, string password, bool mustChangePassword = false)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync();

        var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE app_users
            SET password_hash = $password_hash,
                must_change_password = $must_change_password,
                password_reset_token_hash = NULL,
                password_reset_token_expires_at = NULL
            WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$password_hash", _passwordHasher.Hash(password));
        command.Parameters.AddWithValue("$must_change_password", mustChangePassword ? 1 : 0);

        await command.ExecuteNonQueryAsync();
    }

    public async Task<PasswordResetToken?> CreatePasswordResetTokenAsync(string email)
    {
        var user = await FindByEmailAsync(email);
        if (user is null)
        {
            return null;
        }

        var token = _passwordHasher.GenerateToken();
        var expiresAt = DateTimeOffset.UtcNow.AddHours(2);

        await using var connection = CreateConnection();
        await connection.OpenAsync();

        var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE app_users
            SET password_reset_token_hash = $token_hash,
                password_reset_token_expires_at = $expires_at
            WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$id", user.Id);
        command.Parameters.AddWithValue("$token_hash", _passwordHasher.HashToken(token));
        command.Parameters.AddWithValue("$expires_at", expiresAt.ToString("O"));

        await command.ExecuteNonQueryAsync();

        return new PasswordResetToken
        {
            Token = token,
            ExpiresAt = expiresAt
        };
    }

    public async Task<AppUser?> FindByValidPasswordResetTokenAsync(string token)
    {
        await using var connection = CreateConnection();
        await connection.OpenAsync();

        var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, email, password_hash, role, created_at, must_change_password, password_reset_token_hash, password_reset_token_expires_at
            FROM app_users
            WHERE password_reset_token_hash IS NOT NULL
              AND password_reset_token_expires_at IS NOT NULL;
            """;

        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var user = ReadUser(reader);
            if (user.PasswordResetTokenHash is null ||
                user.PasswordResetTokenExpiresAt is null ||
                user.PasswordResetTokenExpiresAt < DateTimeOffset.UtcNow)
            {
                continue;
            }

            if (_passwordHasher.VerifyToken(token, user.PasswordResetTokenHash))
            {
                return user;
            }
        }

        return null;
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
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(_adminOptions.Password))
        {
            throw new InvalidOperationException("Default admin email and password must be configured.");
        }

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
            INSERT INTO app_users (email, password_hash, role, created_at, must_change_password)
            VALUES ($email, $password_hash, $role, $created_at, $must_change_password);
            """;
        insertCommand.Parameters.AddWithValue("$email", email);
        insertCommand.Parameters.AddWithValue("$password_hash", _passwordHasher.Hash(_adminOptions.Password));
        insertCommand.Parameters.AddWithValue("$role", UserRole.Admin.ToString());
        insertCommand.Parameters.AddWithValue("$created_at", DateTimeOffset.UtcNow.ToString("O"));
        insertCommand.Parameters.AddWithValue("$must_change_password", 1);

        await insertCommand.ExecuteNonQueryAsync();
    }

    private SqliteConnection CreateConnection()
    {
        return new SqliteConnection(_connectionString);
    }

    private static async Task EnsureUserColumnsAsync(SqliteConnection connection)
    {
        var existingColumns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var columnsCommand = connection.CreateCommand();
        columnsCommand.CommandText = "PRAGMA table_info(app_users);";

        await using (var reader = await columnsCommand.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                existingColumns.Add(reader.GetString(1));
            }
        }

        var migrations = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["must_change_password"] = "ALTER TABLE app_users ADD COLUMN must_change_password INTEGER NOT NULL DEFAULT 0;",
            ["password_reset_token_hash"] = "ALTER TABLE app_users ADD COLUMN password_reset_token_hash TEXT NULL;",
            ["password_reset_token_expires_at"] = "ALTER TABLE app_users ADD COLUMN password_reset_token_expires_at TEXT NULL;"
        };

        foreach (var migration in migrations)
        {
            if (existingColumns.Contains(migration.Key))
            {
                continue;
            }

            var alterCommand = connection.CreateCommand();
            alterCommand.CommandText = migration.Value;
            await alterCommand.ExecuteNonQueryAsync();
        }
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
            CreatedAt = DateTimeOffset.Parse(reader.GetString(4)),
            MustChangePassword = reader.GetInt32(5) == 1,
            PasswordResetTokenHash = reader.IsDBNull(6) ? null : reader.GetString(6),
            PasswordResetTokenExpiresAt = reader.IsDBNull(7) ? null : DateTimeOffset.Parse(reader.GetString(7))
        };
    }
}
