// ──────────────────────────────────────────────────────────────────────────────
// Server/Protocol/UploadTimeouts.cs
// 채팅 첨부 이미지 업로드의 시간 상한 계산(순수) — 기본 BaseSec + MB당 PerMbSec(올림), 최대 MaxSec(K2 검토 후속).
// ServerClient.UploadImagesAndSendChat이 장마다 부른다. 관찰·알림 업로드는 관찰 잠금 때문에 30초 상한을 그대로 쓴다(D26).
// EN: Pure timeout for chat-attachment uploads — BaseSec plus PerMbSec per MiB (rounded up), capped at MaxSec, so large
//     captures over slow or remote links are not cut off at a flat 30 s.
// ──────────────────────────────────────────────────────────────────────────────
using System;

namespace OpenMascotAI.Server.Protocol
{
    /// <summary>첨부 업로드 상한(초) 계산.</summary>
    public static class UploadTimeouts
    {
        /// <summary>크기와 무관한 기본 상한(초).</summary>
        public const int BaseSec = 30;
        /// <summary>1MiB마다 더하는 시간(초).</summary>
        public const int PerMbSec = 10;
        /// <summary>상한의 최대값(초).</summary>
        public const int MaxSec = 120;

        /// <summary>bytes 크기의 첨부 한 장을 올릴 때의 timeout(초) — BaseSec + ceil(MiB × PerMbSec), MaxSec을 넘지 않는다. 0 이하는 BaseSec.</summary>
        public static int ForAttachment(long bytes)
        {
            if (bytes <= 0) return BaseSec;
            double extra = Math.Ceiling(bytes / 1048576.0 * PerMbSec);
            return (int)Math.Min(MaxSec, BaseSec + extra);
        }
    }
}
