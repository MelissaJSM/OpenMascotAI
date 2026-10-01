using System;
using System.IO;
using NUnit.Framework;
using OpenMascotAI.Intro;

namespace OpenMascotAI.Intro.Tests
{
    /// <summary>
    /// 다운로드·업데이트 실패 사유 분류(조사 A8 #17) — 실패 문구가 모두 "네트워크 연결을 확인해 주세요"라서 Program Files에 풀어
    /// 쓰기가 막힌 사용자도 네트워크만 의심했다. 파일 쓰기 예외를 권한·디스크 공간으로 나눈다.
    /// </summary>
    public class DownloadFailureTests
    {
        [Test] public void AccessDenied_IsWriteDenied()
            => Assert.AreEqual(DownloadFailureKind.WriteDenied, DownloadFailures.Classify(new UnauthorizedAccessException()));

        [Test] public void Security_IsWriteDenied()
            => Assert.AreEqual(DownloadFailureKind.WriteDenied, DownloadFailures.Classify(new System.Security.SecurityException()));

        [TestCase(unchecked((int)0x80070070))]   // ERROR_DISK_FULL(112)
        [TestCase(unchecked((int)0x80070027))]   // ERROR_HANDLE_DISK_FULL(39)
        public void DiskFullIo_IsDiskFull(int hresult)
            => Assert.AreEqual(DownloadFailureKind.DiskFull, DownloadFailures.Classify(new IOException("disk full", hresult)));

        [Test] public void OtherIo_IsWriteDenied()
            // 공유 위반(32)·경로 없음 등 — 그 자리에 파일을 쓸 수 없다.
            => Assert.AreEqual(DownloadFailureKind.WriteDenied, DownloadFailures.Classify(new IOException("sharing", unchecked((int)0x80070020))));

        [Test] public void IoSubclasses_AreWriteDenied()
        {
            Assert.AreEqual(DownloadFailureKind.WriteDenied, DownloadFailures.Classify(new DirectoryNotFoundException()));
            Assert.AreEqual(DownloadFailureKind.WriteDenied, DownloadFailures.Classify(new PathTooLongException()));
        }

        [Test] public void NonIo_IsOther()
        {
            Assert.AreEqual(DownloadFailureKind.Other, DownloadFailures.Classify(new InvalidOperationException()));
            Assert.AreEqual(DownloadFailureKind.Other, DownloadFailures.Classify(null));
        }

        [Test] public void Wrapped_IsUnwrapped()
            => Assert.AreEqual(DownloadFailureKind.DiskFull,
                DownloadFailures.Classify(new AggregateException(new IOException("disk full", unchecked((int)0x80070070)))));

        [TestCase(unchecked((int)0x80070070), true)]
        [TestCase(unchecked((int)0x80070027), true)]
        [TestCase(unchecked((int)0x80070005), false)]   // 접근 거부
        [TestCase(0, false)]
        public void IsDiskFull(int hresult, bool expected) => Assert.AreEqual(expected, DownloadFailures.IsDiskFull(hresult));
    }
}
