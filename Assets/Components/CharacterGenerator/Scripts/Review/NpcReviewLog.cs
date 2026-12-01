using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace PoliticalShift.Characters
{
    /// <summary>
    /// The file the NPC review writes its verdicts to (#3654): JSON Lines, one
    /// <see cref="NpcReviewRecord"/> per line. Every verdict is appended and written through to
    /// the disk at once - stopping Play, a domain reload or a crash of the editor lose at most
    /// the figure on screen that has no verdict yet. The file is never rewritten, only appended
    /// to, by every session: correcting a verdict appends a line that replaces the earlier one
    /// (<see cref="Effective"/>).
    /// </summary>
    public class NpcReviewLog
    {
        /// <summary>
        /// Recordings/npc-review/ratings.jsonl in the project folder: ignored by git, and kept
        /// by batch-mode runs, which empty Temp/ (not Library/ or a cache path either).
        /// </summary>
        public static string DefaultPath =>
            System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "Recordings", "npc-review", "ratings.jsonl"));

        public NpcReviewLog(string path)
        {
            Path = path;
        }

        public string Path { get; }

        /// <summary>
        /// Appends <paramref name="record"/> as one line and writes it through to the disk
        /// before returning. Throws if it could not be written - the caller must not go on as
        /// if it were saved. A last line cut short (a crash while writing) is closed first, so
        /// it can't swallow this one.
        /// </summary>
        public void Append(NpcReviewRecord record)
        {
            if (record == null)
                throw new ArgumentNullException(nameof(record));

            string folder = System.IO.Path.GetDirectoryName(Path);
            if (!string.IsNullOrEmpty(folder))
                Directory.CreateDirectory(folder);

            // OpenOrCreate, never Create or Truncate: what is in the file stays.
            using var stream = new FileStream(Path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read, 4096,
                FileOptions.WriteThrough);
            bool closeLastLine = false;
            if (stream.Length > 0)
            {
                stream.Seek(-1, SeekOrigin.End);
                closeLastLine = stream.ReadByte() != '\n';
            }

            stream.Seek(0, SeekOrigin.End);
            byte[] bytes = Encoding.UTF8.GetBytes((closeLastLine ? "\n" : string.Empty) + record.ToJson() + "\n");
            stream.Write(bytes, 0, bytes.Length);
            stream.Flush(true);
        }

        /// <summary>Every valid line of the file in order; <paramref name="broken"/> counts the lines that are not.</summary>
        public static List<NpcReviewRecord> Read(string path, out int broken)
        {
            var records = new List<NpcReviewRecord>();
            broken = 0;
            if (!File.Exists(path))
                return records;

            // Shared, so the file can be read while a session appends to it.
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var reader = new StreamReader(stream, Encoding.UTF8);
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                if (string.IsNullOrWhiteSpace(line))
                    continue;

                NpcReviewRecord record = NpcReviewRecord.FromJson(line);
                if (record != null)
                    records.Add(record);
                else
                    broken++;
            }

            return records;
        }

        /// <summary>
        /// The verdicts that count: per figure (session and index) the last line - a
        /// correction replaces what was said before. In the order the figures were first rated.
        /// </summary>
        public static List<NpcReviewRecord> Effective(IEnumerable<NpcReviewRecord> lines)
        {
            var result = new List<NpcReviewRecord>();
            var position = new Dictionary<(string, int), int>();
            foreach (NpcReviewRecord line in lines)
            {
                if (line == null)
                    continue;

                var key = (line.session, line.index);
                if (position.TryGetValue(key, out int at))
                {
                    result[at] = line;
                }
                else
                {
                    position[key] = result.Count;
                    result.Add(line);
                }
            }

            return result;
        }

        /// <summary>The verdicts that count in the file at <paramref name="path"/>.</summary>
        public static List<NpcReviewRecord> ReadEffective(string path) => Effective(Read(path, out _));
    }
}
