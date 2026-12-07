using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Ranpin.Core;

public static class PasswordStore
{
    private const int Iterations = 100_000;
    private const int SaltSize = 16;
    private const int HashSize = 32;

    public static string FilePath => Path.Combine(AppState.Current.Store.Folder, "security.json");

    private sealed class PasswordRecord
    {
        public int Version { get; set; } = 1;
        public string Salt { get; set; } = "";
        public string Hash { get; set; } = "";
        public int Iterations { get; set; } = PasswordStore.Iterations;
    }

    public static bool HasPassword
    {
        get
        {
            try
            {
                var record = Load();
                return record != null &&
                       !string.IsNullOrWhiteSpace(record.Salt) &&
                       !string.IsNullOrWhiteSpace(record.Hash) &&
                       record.Iterations > 0;
            }
            catch
            {
                return false;
            }
        }
    }

    public static bool Verify(string password)
    {
        if (string.IsNullOrEmpty(password))
        {
            return false;
        }

        try
        {
            var record = Load();
            if (record == null)
            {
                return false;
            }

            var salt = Convert.FromBase64String(record.Salt);
            var expected = Convert.FromBase64String(record.Hash);
            var actual = Rfc2898DeriveBytes.Pbkdf2(
                password,
                salt,
                record.Iterations,
                HashAlgorithmName.SHA256,
                expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch
        {
            return false;
        }
    }

    public static bool Set(string password)
    {
        if (string.IsNullOrWhiteSpace(password))
        {
            return false;
        }

        try
        {
            var salt = RandomNumberGenerator.GetBytes(SaltSize);
            var hash = Rfc2898DeriveBytes.Pbkdf2(
                password,
                salt,
                Iterations,
                HashAlgorithmName.SHA256,
                HashSize);

            var record = new PasswordRecord
            {
                Salt = Convert.ToBase64String(salt),
                Hash = Convert.ToBase64String(hash)
            };

            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            var json = JsonSerializer.Serialize(record, new JsonSerializerOptions { WriteIndented = true });
            var temp = FilePath + ".tmp";
            File.WriteAllText(temp, json, new UTF8Encoding(false));
            File.Move(temp, FilePath, overwrite: true);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static PasswordRecord? Load()
    {
        if (!File.Exists(FilePath))
        {
            return null;
        }

        var json = File.ReadAllText(FilePath, Encoding.UTF8);
        return JsonSerializer.Deserialize<PasswordRecord>(json);
    }
}
