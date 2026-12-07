using System.Security.Cryptography;

namespace Ranpin.Core;

public static class SecureRandom
{
    // 返回 (0, 1] 的均匀随机数，使用操作系统 CSPRNG，而不是进程级伪随机序列。
    public static double NextDouble()
    {
        Span<byte> bytes = stackalloc byte[8];
        RandomNumberGenerator.Fill(bytes);
        var value = BitConverter.ToUInt64(bytes) >> 11;
        return (value + 1) * (1.0 / 9007199254740992.0);
    }

    public static int NextInt(int maxExclusive) =>
        maxExclusive <= 1 ? 0 : RandomNumberGenerator.GetInt32(maxExclusive);
}
