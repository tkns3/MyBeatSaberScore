using Newtonsoft.Json;
using System.IO;
using System;

namespace MyBeatSaberScore.Utility
{
    internal static class Json
    {
        public static T? DeserializeFromLocalFile<T>(string path)
        {
            if (!File.Exists(path))
            {
                return default;
            }
            using var sr = File.OpenText(path);
            using var reader = new JsonTextReader(sr);
            var serializer = new JsonSerializer();
            var deserialized = serializer.Deserialize<T>(reader);
            return deserialized;
        }

        public static void SerializeToLocalFile<T>(T data, string path, Formatting format = Formatting.Indented,
            string dateFormat = "yyyy-MM-ddTHH:mm:sszzz")
        {
            var dir = System.IO.Path.GetDirectoryName(path);
            if (dir != null) Directory.CreateDirectory(dir);
            var setting = new JsonSerializerSettings()
            {
                Formatting = format,
                DateFormatString = dateFormat
            };
            var jsonString = JsonConvert.SerializeObject(data, setting);
            File.WriteAllText(path, jsonString, System.Text.Encoding.UTF8);
        }

        public static void SerializeToLocalFileAtomic<T>(T data, string path)
        {
            var temporaryPath = $"{path}.{Guid.NewGuid():N}.tmp";
            try
            {
                SerializeToLocalFile(data, temporaryPath, dateFormat: "o");
                File.Move(temporaryPath, path, overwrite: true);
            }
            finally
            {
                if (File.Exists(temporaryPath))
                {
                    File.Delete(temporaryPath);
                }
            }
        }
    }
}
