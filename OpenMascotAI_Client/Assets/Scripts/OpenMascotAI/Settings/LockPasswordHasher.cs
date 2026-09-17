// ──────────────────────────────────────────────────────────────────────────────
// Settings/LockPasswordHasher.cs
// 잠금 비밀번호의 솔트·SHA256 해시·고정시간 비교·검증 — 엔진 비의존 순수 함수.
// GUI/Lock/LockController가 비밀번호 설정·검증에 쓰고, 값은 LockSettings.pwHash/pwSalt(Base64)에 저장된다.
// EN: Pure salt/SHA256 hashing, constant-time comparison and verification for the lock password.
//     Used by LockController; stored as Base64 in LockSettings.
// ──────────────────────────────────────────────────────────────────────────────
using System;
using System.Security.Cryptography;
using System.Text;

namespace OpenMascotAI.Settings
{
    /// <summary>잠금 비밀번호 솔트·해시·고정시간 비교(엔진 비의존; LockController가 사용).</summary>
    /// <remarks>
    /// 저장 포맷(불변): 솔트 = 16바이트 무작위 → Base64, 해시 = SHA256(salt ‖ UTF8(pw)) → Base64.
    /// 저장·로드 자체는 LockController(SettingsService.Current.locking)가 담당한다.
    /// </remarks>
    public static class LockPasswordHasher
    {
        // 초기 비밀번호
        /// <summary>초기(미설정 시) 비밀번호 — LockController가 해시가 없을 때 이 값으로 등록한다.</summary>
        public const string DefaultPassword = "3545";

        /// <summary>
        /// 암호화용 무작위 Salt를 생성합니다.
        /// </summary>
        public static byte[] GenerateSalt(int size)
        {
            var salt = new byte[size];
            using var rng = RandomNumberGenerator.Create();
            rng.GetBytes(salt);
            return salt;
        }

        /// <summary>
        /// 비밀번호와 Salt를 조합하여 SHA256 해시를 생성합니다.
        /// </summary>
        public static byte[] ComputeHash(string password, byte[] salt)
        {
            using var sha = SHA256.Create();
            var pwBytes = Encoding.UTF8.GetBytes(password);
            var buffer = new byte[salt.Length + pwBytes.Length];
            
            Buffer.BlockCopy(salt, 0, buffer, 0, salt.Length);
            Buffer.BlockCopy(pwBytes, 0, buffer, salt.Length, pwBytes.Length);
            
            return sha.ComputeHash(buffer);
        }

        /// <summary>
        /// 두 바이트 배열을 상수 시간(Constant Time)에 비교합니다.
        /// </summary>
        public static bool FixedTimeEquals(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }

        /// <summary>
        /// 저장된 Base64 솔트·해시에 대해 입력 비밀번호를 검증합니다.
        /// 저장값이 Base64가 아니면(손상) 예외 없이 false.
        /// </summary>
        public static bool Verify(string password, string salt64, string hash64)
        {
            try
            {
                var salt = Convert.FromBase64String(salt64);
                var storedHash = Convert.FromBase64String(hash64);
                var computed = ComputeHash(password, salt);

                // 타이밍 공격 방지를 위한 상수 시간 비교
                return FixedTimeEquals(storedHash, computed);
            }
            catch
            {
                return false;
            }
        }
    }
}
