using System;
using System.Collections.Generic;
using System.IO;
using Lanefront.Sim;
using UnityEngine;

namespace Lanefront.Net
{
    /// <summary>Deterministic binary record of one completed or ongoing match for local replay playback.</summary>
    public sealed class ReplayRecord
    {
        public uint SeedA;
        public uint SeedB;
        public uint DeckMaskA;
        public uint DeckMaskB;
        public readonly List<ReplayCommandEntry> Entries = new List<ReplayCommandEntry>(128);
    }

    /// <summary>Captures commands during live matches and persists the latest replay to Application.persistentDataPath.</summary>
    public static class LastMatchReplayStore
    {
        const byte Magic0 = (byte)'L';
        const byte Magic1 = (byte)'F';
        const byte Magic2 = (byte)'R';
        const byte Magic3 = (byte)'1';
        const int FormatVersion = 1;
        public const int MaxRecordedCommands = 2048;

        static byte[] _inMemoryLatestBlob;

        /// <summary>Returns the canonical local path for the automatically saved most recent match replay.</summary>
        public static string DefaultFilePath => Path.Combine(Application.persistentDataPath, "last_replay.lfr");

        /// <summary>True when either an in-memory or on-disk last-match replay is ready to watch.</summary>
        public static bool HasSavedReplay(string customPath = null)
        {
            if (_inMemoryLatestBlob != null && _inMemoryLatestBlob.Length >= 24)
            {
                return true;
            }

            string path = string.IsNullOrEmpty(customPath) ? DefaultFilePath : customPath;
            return File.Exists(path);
        }

        /// <summary>Serializes a ReplayRecord into a compact little-endian binary blob.</summary>
        public static byte[] ToBytes(ReplayRecord record)
        {
            if (record == null)
            {
                return Array.Empty<byte>();
            }

            int count = Mathf.Min(record.Entries.Count, MaxRecordedCommands);
            using var ms = new MemoryStream(28 + count * 12);
            using var bw = new BinaryWriter(ms);

            bw.Write(Magic0);
            bw.Write(Magic1);
            bw.Write(Magic2);
            bw.Write(Magic3);
            bw.Write(FormatVersion);
            bw.Write(record.SeedA);
            bw.Write(record.SeedB);
            bw.Write(record.DeckMaskA);
            bw.Write(record.DeckMaskB);
            bw.Write(count);

            for (int i = 0; i < count; i++)
            {
                ReplayCommandEntry e = record.Entries[i];
                bw.Write(e.Tick);
                bw.Write(e.Command.PlayerSlot);
                bw.Write(e.Command.SlotIndex);
                bw.Write(e.Command.Lane);
                bw.Write(e.Command.DeployS);
            }

            bw.Flush();
            return ms.ToArray();
        }

        /// <summary>Deserializes a binary blob produced by ToBytes into a ReplayRecord.</summary>
        public static bool TryFromBytes(byte[] bytes, out ReplayRecord record)
        {
            record = null;
            if (bytes == null || bytes.Length < 28)
            {
                return false;
            }

            try
            {
                using var ms = new MemoryStream(bytes, writable: false);
                using var br = new BinaryReader(ms);

                if (br.ReadByte() != Magic0 || br.ReadByte() != Magic1 || br.ReadByte() != Magic2 || br.ReadByte() != Magic3)
                {
                    return false;
                }

                int version = br.ReadInt32();
                if (version != FormatVersion)
                {
                    return false;
                }

                var loaded = new ReplayRecord
                {
                    SeedA = br.ReadUInt32(),
                    SeedB = br.ReadUInt32(),
                    DeckMaskA = br.ReadUInt32(),
                    DeckMaskB = br.ReadUInt32()
                };

                int count = br.ReadInt32();
                if (count < 0 || count > MaxRecordedCommands || bytes.Length < 28 + count * 11)
                {
                    return false;
                }

                for (int i = 0; i < count; i++)
                {
                    int tick = br.ReadInt32();
                    byte playerSlot = br.ReadByte();
                    byte slotIndex = br.ReadByte();
                    byte lane = br.ReadByte();
                    float deployS = br.ReadSingle();
                    loaded.Entries.Add(new ReplayCommandEntry(tick, new PlayCardCommand(playerSlot, slotIndex, lane, deployS)));
                }

                record = loaded;
                return true;
            }
            catch
            {
                record = null;
                return false;
            }
        }

        /// <summary>Saves the replay in memory and writes it atomically to disk when permitted.</summary>
        public static bool SaveLatest(ReplayRecord record, string customPath = null)
        {
            byte[] blob = ToBytes(record);
            if (blob.Length < 28)
            {
                return false;
            }

            _inMemoryLatestBlob = blob;
            string path = string.IsNullOrEmpty(customPath) ? DefaultFilePath : customPath;
            try
            {
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                File.WriteAllBytes(path, blob);
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>Loads the latest saved replay blob cleanly (prefers in-memory cache or reads from disk).</summary>
        public static bool TryLoadLatestBytes(out byte[] blob, string customPath = null)
        {
            if (_inMemoryLatestBlob != null && _inMemoryLatestBlob.Length >= 28)
            {
                blob = _inMemoryLatestBlob;
                return true;
            }

            string path = string.IsNullOrEmpty(customPath) ? DefaultFilePath : customPath;
            if (!File.Exists(path))
            {
                blob = null;
                return false;
            }

            try
            {
                blob = File.ReadAllBytes(path);
                if (blob != null && blob.Length >= 28)
                {
                    _inMemoryLatestBlob = blob;
                    return true;
                }
            }
            catch
            {
                // Ignored cleanly.
            }

            blob = null;
            return false;
        }

        /// <summary>Loads and parses the most recently saved replay record.</summary>
        public static bool TryLoadLatest(out ReplayRecord record, string customPath = null)
        {
            if (TryLoadLatestBytes(out byte[] blob, customPath) && TryFromBytes(blob, out record))
            {
                return true;
            }

            record = null;
            return false;
        }
    }
}
