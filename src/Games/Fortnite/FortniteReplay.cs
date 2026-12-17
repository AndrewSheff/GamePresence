using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace GamePresence
{
    // Only the final event table of completed local v7 recordings is supported.
    internal sealed class FortniteReplay
    {
        internal DateTimeOffset Start;
        internal int Position, EventTime;
        internal int? Kills, Assists;

        private static int Length(BinaryReader r, long end)
        {
            int n = r.ReadInt32();
            if (n < -1024 || n > 2048) throw new InvalidDataException();
            int size = n < 0 ? -2 * n : n;
            if (r.BaseStream.Position + size > end) throw new InvalidDataException();
            return size;
        }

        private static void SkipString(BinaryReader r, long end)
        {
            int bytes = Length(r, end);
            r.BaseStream.Position += bytes;
        }

        private static byte[] Event(BinaryReader r, byte[] key, int bytes, int expected)
        {
            if (bytes != (key == null ? expected : (expected / 16 + 1) * 16)) return null;
            var data = r.ReadBytes(bytes);
            if (data.Length != bytes) return null;
            if (key == null) return data;
            // The game embeds the key in the completed file. No external key source.
            using (var cipher = Aes.Create())
            {
                cipher.Mode = CipherMode.ECB;
                cipher.Padding = PaddingMode.PKCS7;
                cipher.Key = key;
                using (var decrypt = cipher.CreateDecryptor())
                {
                    var result = decrypt.TransformFinalBlock(data, 0, data.Length);
                    return result.Length == expected ? result : null;
                }
            }
        }

        internal static FortniteReplay Read(string file, CancellationToken token)
        {
            try
            {
                using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var r = new BinaryReader(stream))
                {
                    long end = stream.Length;
                    if (r.ReadUInt32() != 0x1CA2E27F || r.ReadInt32() != 7) return null;
                    int versions = r.ReadInt32();
                    if (versions < 0 || versions > 64) return null;
                    stream.Position += 20 * versions;
                    int duration = r.ReadInt32();
                    if (duration <= 0 || duration > 4 * 3600000) return null;
                    stream.Position += 8;
                    SkipString(r, end);
                    if (r.ReadInt32() != 0) return null;
                    var stamp = new DateTime(r.ReadInt64(), DateTimeKind.Unspecified);
                    var zone = TimeZoneInfo.Local;
                    if (zone.IsInvalidTime(stamp) || zone.IsAmbiguousTime(stamp)) return null;
                    var replay = new FortniteReplay { Start = new DateTimeOffset(stamp, zone.GetUtcOffset(stamp)) };
                    int compression = r.ReadInt32(), encrypted = r.ReadInt32(), size = r.ReadInt32();
                    if ((uint)compression > 1 || (uint)encrypted > 1 || size != (encrypted == 1 ? 32 : 0)) return null;
                    byte[] key = size == 0 ? null : r.ReadBytes(size);
                    try
                    {
                        int chunks = 0, statTime = -1;
                        while (stream.Position < end)
                        {
                            token.ThrowIfCancellationRequested();
                            if (++chunks > 16384 || end - stream.Position < 8) return null;
                            int type = r.ReadInt32(), length = r.ReadInt32();
                            long next = stream.Position + length;
                            if (length < 0 || next > end) return null;
                            if (type == 3)
                            {
                                SkipString(r, next);
                                SkipString(r, next);
                                int bytes = Length(r, next);
                                string label = Encoding.ASCII.GetString(r.ReadBytes(bytes)).TrimEnd('\0');
                                bool team = label == "AthenaMatchTeamStats";
                                if (team || label == "AthenaMatchStats")
                                {
                                    if (next - stream.Position < 12) return null;
                                    int time = r.ReadInt32(), finish = r.ReadInt32(), count = r.ReadInt32();
                                    if (time < 0 || finish != time || time > duration + 3000 ||
                                        next - stream.Position != count || (statTime >= 0 && time != statTime)) return null;
                                    var payload = Event(r, key, count, team ? 12 : 48);
                                    if (payload == null) return null;
                                    statTime = time;
                                    if (team)
                                    {
                                        if (replay.Position != 0) return null;
                                        int rank = BitConverter.ToInt32(payload, 4);
                                        int total = BitConverter.ToInt32(payload, 8);
                                        if (rank < 1 || rank > total || total > 100) return null;
                                        replay.Position = rank;
                                    }
                                    else
                                    {
                                        if (replay.Kills.HasValue) return null;
                                        int assists = BitConverter.ToInt32(payload, 8), kills = BitConverter.ToInt32(payload, 12);
                                        if ((uint)assists > 100 || (uint)kills > 100) return null;
                                        replay.Assists = assists;
                                        replay.Kills = kills;
                                    }
                                }
                            }
                            stream.Position = next;
                        }
                        replay.EventTime = statTime;
                        return stream.Length == end && replay.Position > 0 ? replay : null;
                    }
                    finally { if (key != null) Array.Clear(key, 0, key.Length); }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (ArgumentException) { }
            catch (InvalidDataException) { }
            catch (CryptographicException) { }
            return null;
        }
    }
}
