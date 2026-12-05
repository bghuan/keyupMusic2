using System.Text.Json;

namespace keyupMusic4
{
    /// <summary>
    /// 一扇镜像窗的"存档"：源窗口句柄 + 取景范围 + 窗口位置尺寸 + 取景原点/比例/是否无边框。
    /// 程序重启时镜像窗会跟着进程一起消失，靠这份记录在启动后把它原样摆回来
    /// （源窗口（Chrome）没被关，句柄就还有效）。
    /// </summary>
    internal sealed class CropLayout
    {
        public long Source { get; set; }        // 源窗口句柄
        public int SourcePid { get; set; }      // 源窗口所属进程，重启后用来确认句柄没被别人复用

        public int SrcX { get; set; }           // 初始裁剪区（窗口坐标）
        public int SrcY { get; set; }
        public int SrcW { get; set; }
        public int SrcH { get; set; }

        public int BndX { get; set; }           // 取景可活动范围（窗口坐标）
        public int BndY { get; set; }
        public int BndW { get; set; }
        public int BndH { get; set; }

        public int TgtX { get; set; }           // 初始摆放参考的源窗口屏幕矩形
        public int TgtY { get; set; }
        public int TgtW { get; set; }
        public int TgtH { get; set; }

        public int Left { get; set; }           // 镜像窗位置
        public int Top { get; set; }
        public int ClientW { get; set; }
        public int ClientH { get; set; }

        public float OriginX { get; set; }      // 当前取景原点
        public float OriginY { get; set; }
        public double Scale { get; set; }       // 固定比例
        public bool Borderless { get; set; }
        public string Title { get; set; }       // 兜底标题
    }

    /// <summary>镜像窗存档的落盘/读取（log\crop_windows.json）。</summary>
    internal static class CropSession
    {
        // 用程序自己的目录，不用 Directory.GetCurrentDirectory()：
        // 从别的目录（快捷方式、命令行）启动时 cwd 会变，存档就落到别处去了，下次重启读不到。
        private static readonly string FilePath =
            System.IO.Path.Combine(AppContext.BaseDirectory, "log", "crop_windows.json");

        /// <summary>存档文件当前在不在（外部被删/被清过时要能发现，见 ThumbnailCrop.SaveAll）。</summary>
        public static bool Exists => File.Exists(FilePath);

        /// <summary>存档路径（日志用，排查"为什么没恢复"时能直接看到读的是哪个文件）。</summary>
        public static string Path => FilePath;

        private static readonly JsonSerializerOptions Options = new()
        {
            WriteIndented = true
        };

        public static string Serialize(IReadOnlyList<CropLayout> layouts)
        {
            try
            {
                return JsonSerializer.Serialize(layouts, Options);
            }
            catch
            {
                return string.Empty;
            }
        }

        public static void Write(string json)
        {
            if (string.IsNullOrEmpty(json)) return;

            try
            {
                var dir = System.IO.Path.GetDirectoryName(FilePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(FilePath, json);
            }
            catch (Exception ex)
            {
                Log.log("CropSession 保存失败：" + ex.Message);
            }
        }

        public static List<CropLayout> Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return new List<CropLayout>();
                var json = File.ReadAllText(FilePath);
                if (string.IsNullOrWhiteSpace(json)) return new List<CropLayout>();

                return JsonSerializer.Deserialize<List<CropLayout>>(json, Options) ?? new List<CropLayout>();
            }
            catch (Exception ex)
            {
                Log.log("CropSession 读取失败：" + ex.Message);
                return new List<CropLayout>();
            }
        }
    }
}
