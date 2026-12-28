using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace PlayerCameraController
{
    // A single MJPEG stream. Each frame is independently seekable. No microphone or desktop capture.
    public static class KillcamVideo
    {
        public static void Save(string path, IReadOnlyList<byte[]> frames, int width, int height, int fps)
        {
            if (frames.Count == 0 || fps < 1) throw new ArgumentException("No replay frames");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using var writer = new BinaryWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write));
            var stream = writer.BaseStream;
            int largest = 0;
            foreach (var frame in frames) largest = Math.Max(largest, frame.Length);
            void Tag(string name) => writer.Write(Encoding.ASCII.GetBytes(name));
            long Start(string name)
            {
                Tag(name);
                long pos = stream.Position;
                writer.Write(0);
                return pos;
            }
            void Finish(long pos)
            {
                long end = stream.Position;
                stream.Position = pos;
                writer.Write(checked((int)(end - pos - 4)));
                stream.Position = end;
                if ((end & 1) != 0) writer.Write((byte)0);
            }
            long riff = Start("RIFF");
            Tag("AVI ");
            long header = Start("LIST");
            Tag("hdrl");
            long main = Start("avih");
            writer.Write(1000000 / fps);
            writer.Write(largest * fps);
            writer.Write(0);
            writer.Write(0x10); // AVIF_HASINDEX
            writer.Write(frames.Count);
            writer.Write(0);
            writer.Write(1);
            writer.Write(largest);
            writer.Write(width);
            writer.Write(height);
            writer.Write(new byte[16]);
            Finish(main);
            long streams = Start("LIST");
            Tag("strl");
            long info = Start("strh");
            Tag("vids");
            Tag("MJPG");
            writer.Write(new byte[12]);
            writer.Write(1);
            writer.Write(fps);
            writer.Write(0);
            writer.Write(frames.Count);
            writer.Write(largest);
            writer.Write(-1);
            writer.Write(0);
            writer.Write(0);
            writer.Write((short)width);
            writer.Write((short)height);
            Finish(info);
            long format = Start("strf");
            writer.Write(40);
            writer.Write(width);
            writer.Write(height);
            writer.Write((short)1);
            writer.Write((short)24);
            Tag("MJPG");
            writer.Write(width * height * 3);
            writer.Write(new byte[16]);
            Finish(format);
            Finish(streams);
            Finish(header);
            long movie = Start("LIST");
            Tag("movi");
            int[] offsets = new int[frames.Count];
            for (int i = 0; i < frames.Count; i++)
            {
                offsets[i] = checked((int)(stream.Position - movie - 4));
                long chunk = Start("00dc");
                writer.Write(frames[i]);
                Finish(chunk);
            }
            Finish(movie);
            long index = Start("idx1");
            for (int i = 0; i < frames.Count; i++)
            {
                Tag("00dc");
                writer.Write(0x10);
                writer.Write(offsets[i]);
                writer.Write(frames[i].Length);
            }
            Finish(index);
            Finish(riff);
        }
    }
}
