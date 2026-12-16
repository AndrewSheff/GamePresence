using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace GamePresence
{
    // The uncompressed metadata table in a Siege "dissect" round replay.
    // All strings are length-prefixed. Only this table is needed for the card.
    internal sealed class SiegeRound
    {
        internal long StartMilliseconds;
        internal long EndMilliseconds;
        internal GameActivity Activity;

        private sealed class Player
        {
            internal string Id, Profile, Team, Operator;
        }

        private static string ReadString(BinaryReader reader, int limit)
        {
            long length = reader.ReadInt64();
            if (length < 0 || length > limit || reader.BaseStream.Position + length > 131072)
                throw new InvalidDataException("Unsupported replay string length.");
            var bytes = reader.ReadBytes((int)length);
            if (bytes.Length != length) throw new EndOfStreamException();
            return Encoding.UTF8.GetString(bytes);
        }

        internal static SiegeRound Read(Stream stream, int roundNumber)
        {
            using (var reader = new BinaryReader(stream, Encoding.UTF8, true))
            {
                if (Encoding.ASCII.GetString(reader.ReadBytes(8)) != "dissect\0") return null;
                reader.ReadUInt32();
                ReadString(reader, 256);
                reader.ReadUInt64();
                long count = reader.ReadInt64();
                if (count < 1 || count > 1024) return null;

                var players = new List<Player>();
                Player player = null;
                string recorder = null, profile = null, playlist = null, mode = null;
                long start = 0, end = 0;
                var score = new int?[2];
                for (int i = 0; i < count; i++)
                {
                    string key = ReadString(reader, 128);
                    string value = ReadString(reader, 4096);
                    switch (key)
                    {
                        case "playerid": player = new Player { Id = value }; players.Add(player); break;
                        case "profileid": if (player != null) player.Profile = value; break;
                        case "team": if (player != null) player.Team = value; break;
                        case "rolename": if (player != null) player.Operator = value; break;
                        case "recordingplayerid": recorder = value; break;
                        case "recordingprofileid": profile = value; break;
                        case "matchtype": playlist = Playlist(value); break;
                        case "gamemodeid": mode = Mode(value); break;
                        case "teamscore0": score[0] = Score(value); break;
                        case "teamscore1": score[1] = Score(value); break;
                        case "starttime": long.TryParse(value, out start); break;
                        case "endtime": long.TryParse(value, out end); break;
                    }
                }

                if (start <= 0 || end < start || !score[0].HasValue || !score[1].HasValue) return null;
                var own = players.Where(p => p.Id == recorder && !string.IsNullOrEmpty(recorder)
                    && (string.IsNullOrEmpty(profile) || string.Equals(p.Profile, profile, StringComparison.OrdinalIgnoreCase))).ToList();
                var parts = new List<string> { Strings.Get("AfterRound") + roundNumber };
                string operatorName = null;
                if (own.Count == 1)
                {
                    var me = own[0];
                    if (me.Team == "0" || me.Team == "1")
                    {
                        int side = me.Team == "0" ? 0 : 1;
                        parts.Insert(0, score[side] + "–" + score[1 - side]);
                    }
                    if (!string.IsNullOrWhiteSpace(me.Operator) && me.Operator.Length <= 24 &&
                        me.Operator.All(c => char.IsLetter(c) || c == ' ' || c == '-'))
                        operatorName = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(me.Operator.ToLowerInvariant());
                }
                return new SiegeRound
                {
                    StartMilliseconds = start,
                    EndMilliseconds = end,
                    Activity = new GameActivity
                    {
                        GameId = "r6siege",
                        Details = string.Join(" · ", new[] { operatorName, playlist, mode }.Where(s => s != null)),
                        State = string.Join(" · ", parts)
                    }
                };
            }
        }

        private static int? Score(string value)
        {
            int n;
            return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out n) && n <= 999 ? (int?)n : null;
        }

        private static string Playlist(string id)
        {
            switch (id)
            {
                case "1": return Strings.Get("QuickMatch");
                case "2": return Strings.Get("Ranked");
                case "3": case "4": return Strings.Get("Custom");
                case "8": return Strings.Get("Standard");
                case "9": return Strings.Get("Unranked");
                default: return null;
            }
        }

        private static string Mode(string id)
        {
            switch (id)
            {
                case "327933806": case "400168582901": return Strings.Get("Bomb");
                case "1983085217": return Strings.Get("SecureArea");
                case "2838806006": return Strings.Get("Hostage");
                default: return null;
            }
        }
    }
}
