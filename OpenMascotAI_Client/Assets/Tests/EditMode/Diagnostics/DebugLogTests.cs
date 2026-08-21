using NUnit.Framework;
using OpenMascotAI.Diagnostics;
using UnityEngine;

namespace OpenMascotAI.Diagnostics.Tests
{
    public class DebugLogTests
    {
        [SetUp] public void ClearBuffer() => DebugLog.Buffer.Clear();

        [Test]
        public void Verbose_AddsVerboseEntry_ToSharedBuffer()
        {
            DebugLog.Verbose("hello");
            var s = DebugLog.Buffer.Snapshot();
            Assert.AreEqual(1, s.Count);
            Assert.AreEqual(DebugLogLevel.Verbose, s[0].Level);
            Assert.AreEqual("hello", s[0].Message);
        }

        [Test]
        public void AddUnityLog_MapsLogTypes()
        {
            DebugLog.AddUnityLog("l", "", LogType.Log);
            DebugLog.AddUnityLog("w", "", LogType.Warning);
            DebugLog.AddUnityLog("e", "", LogType.Error);
            DebugLog.AddUnityLog("a", "", LogType.Assert);
            var s = DebugLog.Buffer.Snapshot();
            Assert.AreEqual(DebugLogLevel.Log, s[0].Level);
            Assert.AreEqual(DebugLogLevel.Warning, s[1].Level);
            Assert.AreEqual(DebugLogLevel.Error, s[2].Level);
            Assert.AreEqual(DebugLogLevel.Error, s[3].Level);
        }

        [Test]
        public void AddUnityLog_Exception_AppendsFirstStackLine()
        {
            DebugLog.AddUnityLog("NullReferenceException: x", "Foo.Bar () (at Assets/Foo.cs:12)\nBaz.Qux ()", LogType.Exception);
            var s = DebugLog.Buffer.Snapshot();
            Assert.AreEqual(DebugLogLevel.Error, s[0].Level);
            Assert.AreEqual("NullReferenceException: x @ Foo.Bar () (at Assets/Foo.cs:12)", s[0].Message);
        }
    }
}
