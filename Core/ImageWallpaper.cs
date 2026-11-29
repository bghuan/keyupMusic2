using Microsoft.VisualBasic.FileIO;
using Microsoft.Win32;
using System.Diagnostics;
using System.Text;
using static keyupMusic4.Native;
using SearchOption = System.IO.SearchOption; // 需要添加引用

namespace keyupMusic4
{
    public partial class Common
    {
        // 壁纸样式常量
        public const int SPI_SETDESKWALLPAPER = 20;
        public const int SPIF_UPDATEINIFILE = 0x01;
        public const int SPIF_SENDCHANGE = 0x02;

        // 请求状态管理（currentRequest/cancellationToken/debounceTimer/requestCounter 为不可达死代码，已清理）
        private static readonly object requestLock = new object();

        private class WallpaperRequest
        {
            public bool Force { get; set; }
            public string FilePath { get; set; }
            public WallpaperStyle Style { get; set; }
            public Action<bool, string> Callback { get; set; }
            public CancellationToken Token { get; set; }
            public int RequestId { get; set; }
        }
        // 壁纸设置开关：默认关闭（保持基线"禁用"行为）；长按 ESC / 拖到右下角 → 关闭；Super+F6 → 打开
        // 持久化到 config.txt（WallpaperEnabled = 1/0），重启后保持上次状态
        public static bool WallpaperEnabled
        {
            get => ConfigValue(ConfigWallpaperEnabled) == "1";
            set => ConfigValue(ConfigWallpaperEnabled, value ? "1" : "0");
        }

        public static void SetDesktopWallpaperFull()
        {
            var currentPath = GetWallpaperFromRegistry();
            if (!currentPath.Contains(Common.keyupMusic)) return;

            // 只从 "1" 文件夹顺序换（不再随机）
            SetDesktopWallpaper(GetNextWallpaper(), WallpaperStyle.Stretched, true);
        }
        // 优化后的壁纸设置方法（最后触发的请求会使之前的无效）
        // 开关：默认关闭（基线行为），长按 ESC / 拖到右下角关闭，Super+F6 打开
        public static void SetDesktopWallpaper(string filePath, WallpaperStyle style = WallpaperStyle.Fit, bool force = false)
        {
            if (!WallpaperEnabled) return;
            if (!force)
            {
                var currentPath = GetWallpaperFromRegistry();
                if (!currentPath.Contains(Common.keyupMusic)) return;
                if (!currentPath.Contains("downloaded_images")) return;
            }

            // 检查文件是否存在
            if (!File.Exists(filePath))
            {
                Console2.WriteLine("错误: 文件不存在 - " + filePath);
                return;
            }
            {
                var fileName = Path.GetFileName(filePath).Replace("webp", "jpg");
                var bigfilePath = Path.Combine(Directory.GetCurrentDirectory(), "image", "downloaded_images", "1", fileName);
                if (File.Exists(bigfilePath))
                {
                    File.Copy(filePath, _wallpapersPath_current, true);
                    filePath = bigfilePath;
                }
            }
            //if (!force && !filePath.Split("\\").Contains("1"))
            //{
            //    var sourPath = filePath;
            //    filePath = _wallpapersPath_output;
            //    ConvertAndResize(sourPath, _wallpapersPath_output);
            //}
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop", true))
                SetWallpaperStyle(style, key);
            int result = SystemParametersInfo(SPI_SETDESKWALLPAPER, 0, filePath, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);
        }
        private static void SetWallpaperStyle(WallpaperStyle style, RegistryKey key)
        {
            switch (style)
            {
                case WallpaperStyle.Centered:
                    key.SetValue("WallpaperStyle", "1");  // 居中
                    key.SetValue("TileWallpaper", "0"); // 不平铺
                    break;
                case WallpaperStyle.Tiled:
                    key.SetValue("WallpaperStyle", "1");  // 居中（但会平铺）
                    key.SetValue("TileWallpaper", "1"); // 平铺
                    break;
                case WallpaperStyle.Stretched:
                    key.SetValue("WallpaperStyle", "2");  // 拉伸
                    key.SetValue("TileWallpaper", "0"); // 不平铺
                    break;
                case WallpaperStyle.Fit:
                    key.SetValue("WallpaperStyle", "6");  // 适应（保持比例）
                    key.SetValue("TileWallpaper", "0"); // 不平铺
                    break;
                case WallpaperStyle.Fill:
                    key.SetValue("WallpaperStyle", "10"); // 填充（保持比例，可能裁剪）
                    key.SetValue("TileWallpaper", "0"); // 不平铺
                    break;
                case WallpaperStyle.Original:
                    key.SetValue("WallpaperStyle", "0");  // 原始大小
                    key.SetValue("TileWallpaper", "0"); // 不平铺
                    break;
            }
        }
        public static void GoodDesktopWallpaper()
        {
            var currentPath = GetWallpaperFromRegistry();
            if (!currentPath.Contains(Common.keyupMusic)) return;
            string GoodWallpapersPath = Path.Combine(
Directory.GetCurrentDirectory(), "image", "downloaded_images", "2");
            Directory.CreateDirectory(GoodWallpapersPath);
            var CurrentWallpaperPath = GetCurrentWallpaperPath();
            var fileName = Path.GetFileName(GetCurrentWallpaperPath());
            GoodWallpapersPath = Path.Combine(GoodWallpapersPath, fileName);
            if (File.Exists(GoodWallpapersPath)) return;
            File.Copy(CurrentWallpaperPath, GoodWallpapersPath);
            play_sound_di();
        }
        public static string wallpapersPath = Path.Combine(
        Directory.GetCurrentDirectory(), "image", "downloaded_images");
        public static string wallpapersPath_big_current => Path.Combine(
        Directory.GetCurrentDirectory(), "image", "downloaded_images", "1", Path.GetFileName(GetCurrentWallpaperPath()).Replace("webp", "jpg"));
        //private static string stateFilePath = Path.Combine(
        //    Directory.GetCurrentDirectory(), "log", "wallpaper_state.json");
        private static string smallPath = Path.Combine(wallpapersPath, "3small");

        public static string _wallpapersPath_output = Path.Combine(wallpapersPath, "0", "output.webp");

        public static string _wallpapersPath_intput = Path.Combine(wallpapersPath, "0", "intput.webp");

        public static string _wallpapersPath_current = Path.Combine(wallpapersPath, "0", "current.webp");
        public static string _wallpapersPath_no_border = Path.Combine(wallpapersPath, "0", "no_border.webp");
        public static string _wallpapersPath_temp = Path.Combine(wallpapersPath, "0", "temp.webp");

        // 缓存目录结构和文件信息
        private static Dictionary<string, List<string>> idToFilesMap = new Dictionary<string, List<string>>();
        private static List<string> allIds = new List<string>();
        private static int currentIdIndex = -1;
        private static int currentFileIndex = -1;

        public static void OpenDir(string id)
        {
            if (id.Length != 5) return;
            string idPath = Path.Combine(wallpapersPath, id);
            //if (Directory.Exists(idPath)) { Directory.Delete(idPath, recursive: true); }
            Process.Start("explorer.exe", idPath);
        }
        public static void DeleteDir(string id)
        {
            if (id.Length != 5) return;
            string idPath = Path.Combine(wallpapersPath, id);
            //if (Directory.Exists(idPath)) { Directory.Delete(idPath, recursive: true); }

            try
            {
                FileSystem.DeleteDirectory(
                    idPath,
                    UIOption.OnlyErrorDialogs,
                    RecycleOption.SendToRecycleBin
                );
            }
            catch (Exception)
            {
                MessageBox.Show("can't delete");
            }
        }

        public static int min_size = 40;
        static int iii = 0;
        public static void MoveSmallFilesRecursive(string sourceDir = "", string destDir = "")
        {
            if ((iii++ > 1000)) { MessageBox.Show("MoveSmallFilesRecursive over 1000" + sourceDir + destDir); return; }
            if (string.IsNullOrEmpty(sourceDir))
                sourceDir = wallpapersPath;
            if (string.IsNullOrEmpty(destDir))
                destDir = smallPath;
            if (sourceDir.Contains("small")) return;
            // 创建目标目录（如果不存在）
            if (!Directory.Exists(destDir))
            {
                Directory.CreateDirectory(destDir);
            }

            try
            {
                // 处理当前目录下的文件
                foreach (string filePath in Directory.GetFiles(sourceDir))
                {
                    FileInfo fileInfo = new FileInfo(filePath);

                    // 检查文件大小（100KB = 100 * 1024 字节）
                    if (fileInfo.Length < min_size * 1024)
                    {
                        string destFilePath = Path.Combine(destDir, fileInfo.Name);

                        // 处理同名文件（添加数字后缀）
                        if (File.Exists(destFilePath))
                        {
                            destFilePath = GetUniqueFilePath(destDir, fileInfo.Name);
                        }

                        // 移动文件
                        fileInfo.MoveTo(destFilePath);
                        Console2.WriteLine($"已移动: {filePath} -> {destFilePath}");
                    }
                }

                // 递归处理子目录
                foreach (string subDir in Directory.GetDirectories(sourceDir))
                {
                    string subDirName = Path.GetFileName(subDir);
                    //string destSubDir = Path.Combine(destDir, subDirName);

                    MoveSmallFilesRecursive(subDir, destDir);
                }
            }
            catch (UnauthorizedAccessException)
            {
                Console2.WriteLine($"警告: 访问被拒绝 - {sourceDir}");
            }
            catch (DirectoryNotFoundException)
            {
                Console2.WriteLine($"警告: 目录不存在 - {sourceDir}");
            }
            catch (Exception ex)
            {
                Console2.WriteLine($"处理目录 {sourceDir} 时出错: {ex.Message}");
            }
        }

        // 生成唯一文件名（处理同名冲突）
        static string GetUniqueFilePath(string directory, string originalName)
        {
            string fileName = Path.GetFileNameWithoutExtension(originalName);
            string fileExt = Path.GetExtension(originalName);
            int counter = 1;

            string newPath;
            do
            {
                newPath = Path.Combine(directory, $"{fileName}({counter}){fileExt}");
                counter++;
            } while (File.Exists(newPath));

            return newPath;
        }
        public static List<string> GetAllFiles(string directoryPath, bool includeSubdirectories = true)
        {
            try
            {
                // 检查目录是否存在
                if (!Directory.Exists(directoryPath))
                {
                    Console2.WriteLine($"错误：目录 '{directoryPath}' 不存在");
                    return new List<string>();
                }

                // 获取文件的搜索选项（是否包含子目录）
                SearchOption searchOption = includeSubdirectories
                    ? SearchOption.AllDirectories
                    : SearchOption.TopDirectoryOnly;

                // 获取所有文件的完整路径
                string[] filePaths = Directory.GetFiles(directoryPath, "*", searchOption);

                // 提取文件名（不包含路径）
                List<string> fileNames = new List<string>();
                foreach (string filePath in filePaths)
                {
                    fileNames.Add(Path.GetFileName(filePath));
                }

                return fileNames;
            }
            catch (Exception ex)
            {
                Console2.WriteLine($"获取文件时发生错误: {ex.Message}");
                return new List<string>();
            }
        }
        // 初始化壁纸管理器（异步加载目录结构）
        public static async Task InitializeFromCurrentWallpaper()
        {
            if (!Directory.Exists(wallpapersPath))
            {
                Directory.CreateDirectory(wallpapersPath);
                return;
            }

            // 并行加载状态和扫描目录
            //var loadStateTask = Task.Run(() => LoadState());
            var scanDirTask = Task.Run(() => { ScanDirectories(); LoadState(); });

            await Task.WhenAll(scanDirTask);

            // 验证当前状态
            ValidateCurrentState();
        }

        // 扫描目录并缓存文件信息
        private static void ScanDirectories()
        {
            try
            {
                // 用户要求：三个文件夹固定顺序 —— "1"、"11"、".."（父目录），左右键循环切换，各自保留进度记忆
                allIds = new List<string>();
                if (Directory.Exists(Path.Combine(wallpapersPath, "1"))) allIds.Add("1");
                if (Directory.Exists(Path.Combine(wallpapersPath, "11"))) allIds.Add("11");
                // ".." = downloaded_images 的上一级目录（其根下的图片也纳入循环，不递归子目录）
                if (Directory.Exists(Path.GetFullPath(Path.Combine(wallpapersPath, "..")))) allIds.Add("..");

                idToFilesMap = new Dictionary<string, List<string>>();
                // 并行扫描每个ID目录下的图片文件
                Parallel.ForEach(allIds, id =>
                {
                    string idPath = Path.Combine(wallpapersPath, id);
                    var imageFiles = GetImageFiles(idPath);

                    lock (idToFilesMap)
                    {
                        idToFilesMap[id] = imageFiles;
                    }
                });
            }
            catch (Exception ex)
            {
                Console2.WriteLine($"扫描目录时出错: {ex.Message}");
            }
        }

        // 获取下一张壁纸（O(1) 时间复杂度）
        public static string GetNextWallpaper()
        {
            if (allIds.Count == 0) return null;

            // 如果是首次调用，初始化当前位置
            if (currentIdIndex == -1 || currentFileIndex == -1)
            {
                ResetToFirstFile();
                return GetCurrentWallpaperPath();
            }

            // 尝试获取当前ID中的下一个文件
            // 注意：不再判断"注册表当前壁纸必须是程序设置才前进"——
            // ESC 短按 SetDesktopToBlack 清空壁纸后注册表不再是 keyupMusic 路径，
            // 若保留判断会导致下次开启时卡住不前（表现为进度丢失）。
            // 进度（CurrentId/CurrentFile）由 SaveState 持久化，清空不影响，直接前进即可。
            var files = idToFilesMap[allIds[currentIdIndex]];
            if (files.Count == 0) return null;

            // 只在当前文件夹内循环（1 / 11 各自独立，不跨文件夹）
            if (currentFileIndex < files.Count - 1)
                currentFileIndex++;
            else
                currentFileIndex = 0;

            SaveState();
            return GetCurrentWallpaperPath();
        }

        // 从当前进度跳转 N 张（O(1) 时间复杂度）
        // step > 0 向后跳 N 张；step < 0 向前跳 |N| 张；超出范围在当前 ID 文件夹内循环
        public static string GetNextWallpaper(int step)
        {
            if (allIds.Count == 0) return null;

            // 如果是首次调用，初始化当前位置
            if (currentIdIndex == -1 || currentFileIndex == -1)
            {
                ResetToFirstFile();
                return GetCurrentWallpaperPath();
            }

            var files = idToFilesMap[allIds[currentIdIndex]];
            if (files.Count == 0) return null;

            currentFileIndex = (currentFileIndex + step) % files.Count;
            if (currentFileIndex < 0) currentFileIndex += files.Count;

            SaveState();
            return GetCurrentWallpaperPath();
        }

        // 获取上一张壁纸（O(1) 时间复杂度）
        public static string GetPreviousWallpaper()
        {
            if (allIds.Count == 0) return null;

            // 如果是首次调用，初始化到最后一个文件
            if (currentIdIndex == -1 || currentFileIndex == -1)
            {
                GoToLastFile();
                return GetCurrentWallpaperPath();
            }

            // 尝试获取当前ID中的上一个文件
            // 只在当前文件夹内循环（1 / 11 各自独立，不跨文件夹）
            var files = idToFilesMap[allIds[currentIdIndex]];
            if (files.Count == 0) return null;

            if (currentFileIndex > 0)
                currentFileIndex--;
            else
                currentFileIndex = files.Count - 1; // 回本文件夹最后一张

            SaveState();
            return GetCurrentWallpaperPath();
        }

        // 获取下一个ID文件夹的第一张壁纸（O(1) 时间复杂度）
        public static string GetNextIdFolder()
        {
            if (allIds.Count == 0) return null;

            // 如果是首次调用，初始化当前位置
            if (currentIdIndex == -1)
            {
                ResetToFirstFile();
                return GetCurrentWallpaperPath();
            }

            // 移动到下一个ID
            //currentIdIndex = (currentIdIndex + 1) % allIds.Count;
            lastId = currentIdIndex;
            currentIdIndex = new Random().Next(0, allIds.Count);
            currentFileIndex = 0;

            // 跳过空的ID文件夹
            while (idToFilesMap[allIds[currentIdIndex]].Count == 0)
            {
                currentIdIndex = (currentIdIndex + 1) % allIds.Count;
            }

            SaveState();
            return GetCurrentWallpaperPath();
        }
        static int lastId = 0;

        // 各文件夹独立进度记忆（id -> 文件索引），左右键切换时恢复
        static Dictionary<string, int> folderFileIndex = new Dictionary<string, int>();

        // 获取上一个ID文件夹的最后一张壁纸（O(1) 时间复杂度）
        public static string GetPreviousIdFolder()
        {
            if (allIds.Count == 0) return null;

            // 如果是首次调用，初始化到最后一个ID
            if (currentIdIndex == -1)
            {
                GoToLastFile();
                return GetCurrentWallpaperPath();
            }

            // 移动到上一个ID
            //currentIdIndex = (currentIdIndex - 1 + allIds.Count) % allIds.Count;
            if (currentIdIndex == lastId) currentIdIndex = (currentIdIndex - 1 + allIds.Count) % allIds.Count;
            else
                currentIdIndex = lastId;
            currentFileIndex = 0;

            // 跳过空的ID文件夹
            while (currentFileIndex < 0)
            {
                currentIdIndex = (currentIdIndex - 1 + allIds.Count) % allIds.Count;
                currentFileIndex = idToFilesMap[allIds[currentIdIndex]].Count - 1;
            }

            SaveState();
            return GetCurrentWallpaperPath();
        }

        // 辅助方法
        public static string GetCurrentWallpaperPath()
        {
            if (currentIdIndex < 0 || currentIdIndex >= allIds.Count)
                return null;

            var currentId = allIds[currentIdIndex];
            if (currentFileIndex < 0 || currentFileIndex >= idToFilesMap[currentId].Count)
                return null;

            return Path.Combine(wallpapersPath, currentId, idToFilesMap[currentId][currentFileIndex]);
        }

        private static void ResetToFirstFile()
        {
            if (allIds.Count > 0)
            {
                currentIdIndex = 0;
                // 找到第一个非空ID文件夹
                while (idToFilesMap[allIds[currentIdIndex]].Count == 0 && currentIdIndex < allIds.Count - 1)
                {
                    currentIdIndex++;
                }
                currentFileIndex = 0;
                SaveState();
            }
        }

        private static void GoToLastFile()
        {
            if (allIds.Count > 0)
            {
                currentIdIndex = allIds.Count - 1;
                // 找到最后一个非空ID文件夹
                while (idToFilesMap[allIds[currentIdIndex]].Count == 0 && currentIdIndex > 0)
                {
                    currentIdIndex--;
                }
                currentFileIndex = idToFilesMap[allIds[currentIdIndex]].Count - 1;
                SaveState();
            }
        }

        private static List<string> GetImageFiles(string directory)
        {
            try
            {
                string[] imageExtensions = { ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".webp" };
                return Directory.GetFiles(directory)
                    .Where(f => imageExtensions.Contains(Path.GetExtension(f).ToLower()))
                    .OrderBy(f => f)
                    .Select(f => Path.GetFullPath(f))   // 规范化 ".." 段，壁纸 API 需要真实路径
                    .ToList();
            }
            catch (Exception ex)
            {
                Console2.WriteLine($"获取图片文件时出错: {ex.Message}");
                return new List<string>();
            }
        }

        private static void LoadState()
        {
            var CurrentId = ConfigValue(ConfigCurrentId);
            var CurrentFile = ConfigValue(ConfigCurrentFile);
            if (allIds.Contains(CurrentId))
            {
                currentIdIndex = allIds.IndexOf(CurrentId);
                var files = idToFilesMap[CurrentId];
                if (files.Contains(CurrentFile))
                {
                    currentFileIndex = files.IndexOf(CurrentFile);
                }
                else { currentFileIndex = 0; }
            }
        }

        private static void SaveState()
        {
            try
            {
                var CurrentId = currentIdIndex >= 0 && currentIdIndex < allIds.Count ? allIds[currentIdIndex] : null;
                var CurrentFile = currentFileIndex >= 0 && currentIdIndex < allIds.Count
                        ? idToFilesMap[allIds[currentIdIndex]][currentFileIndex] : null;

                ConfigValue(ConfigCurrentId, CurrentId);
                ConfigValue(ConfigCurrentFile, CurrentFile);

                // 同步当前文件夹的独立进度记忆（1 / 11 / .. 各自保留，左右切换时恢复）
                if (CurrentId == "1") ConfigValue(ConfigCurrentFile1, CurrentFile);
                else if (CurrentId == "11") ConfigValue(ConfigCurrentFile11, CurrentFile);
                else if (CurrentId == "..") ConfigValue(ConfigCurrentFileParent, CurrentFile);
                if (CurrentId != null && currentFileIndex >= 0)
                    folderFileIndex[CurrentId] = currentFileIndex;
            }
            catch (Exception ex)
            {
                Console2.WriteLine($"保存状态时出错: {ex.Message}");
            }
        }

        // 在 "1" → "11" → ".." 三个文件夹间前后切换，恢复各自记忆的进度（左右键调用）
        // step = +1 下一个（右），-1 上一个（左），首尾循环
        public static string SwitchWallpaperFolder(int step = 1)
        {
            if (allIds.Count < 2) return GetCurrentWallpaperPath();

            // 按方向前后移动（allIds 固定顺序 ["1","11",".."]，首尾循环）
            if (currentIdIndex < 0) currentIdIndex = 0;
            currentIdIndex = (currentIdIndex + step) % allIds.Count;
            if (currentIdIndex < 0) currentIdIndex += allIds.Count;

            // 恢复目标文件夹记忆的进度（优先 config 持久化，其次内存字典）
            var newId = allIds[currentIdIndex];
            string cfgFile = newId == "1" ? ConfigValue(ConfigCurrentFile1)
                          : newId == "11" ? ConfigValue(ConfigCurrentFile11)
                          : newId == ".." ? ConfigValue(ConfigCurrentFileParent) : "";
            var files = idToFilesMap[newId];
            if (files != null && files.Count > 0)
            {
                if (cfgFile != "" && files.Contains(cfgFile))
                    currentFileIndex = files.IndexOf(cfgFile);
                else if (folderFileIndex.ContainsKey(newId))
                    currentFileIndex = folderFileIndex[newId];
                else
                    currentFileIndex = 0;
            }
            else
            {
                currentFileIndex = 0;
            }

            SaveState();
            return GetCurrentWallpaperPath();
        }

        private static void ValidateCurrentState()
        {
            // 确保当前位置有效
            if (currentIdIndex < 0 || currentIdIndex >= allIds.Count ||
                currentFileIndex < 0 || currentFileIndex >= idToFilesMap[allIds[currentIdIndex]].Count)
            {
                var CurrentId = ConfigValue(ConfigCurrentId);
                var CurrentFile = ConfigValue(ConfigCurrentFile);
                if (allIds.Contains(CurrentId))
                {
                    currentIdIndex = allIds.IndexOf(CurrentId);
                    var files = idToFilesMap[CurrentId];
                    if (files.Contains(CurrentFile))
                    {
                        currentFileIndex = files.IndexOf(CurrentFile);
                    }
                }
                ResetToFirstFile();
                throw new Exception("当前状态无效，重置到第一个文件" + currentIdIndex + " " + currentFileIndex + " " + CurrentId + " " + CurrentFile);
            }
        }

        public static void DeleteCurrentWallpaper()
        {
            //if (!can_set_wallpaper)
            //    return;
            var _currentPath = GetWallpaperFromRegistry();
            if (!_currentPath.Contains(keyupMusic)) return;
            if (IsDesktopFocused() || isctrl() || ProcessName == cs2) { } else return;
            //if (ali_image_success_time.AddSeconds(3) > DateTime.Now) return;
            string currentPath = _currentPath;
            if (string.IsNullOrEmpty(currentPath) || !File.Exists(currentPath))
            {
                Console2.WriteLine("当前壁纸不存在或路径无效");
                return;
            }

            try
            {
                //if (_currentPath == GetCurrentWallpaperPath())
                //{
                //    // 获取当前文件信息
                //    string currentId = allIds[currentIdIndex];
                //    string currentFile = idToFilesMap[currentId][currentFileIndex];
                //    idToFilesMap[currentId].Remove(currentFile);
                //}

                //SetDesktopToBlack();
                //Sleep(100);
                play_sound_di2();
                // 移动到下一个壁纸
                //SetDesktopWallpaper(GetCurrentWallpaperPath(), WallpaperStyle.Fit);
                SetDesktopWallpaper(GetNextWallpaper(), WallpaperStyle.Fit, true);

                FileSystem.DeleteFile(
                    currentPath,
                    UIOption.OnlyErrorDialogs,
                    RecycleOption.SendToRecycleBin
                );
                InitializeFromCurrentWallpaper();
            }
            catch (Exception ex)
            {
                Console2.WriteLine($"删除壁纸时出错: {ex.Message}");
            }
        }// 查找相同的 PNG 文件
        public static List<string> FindDuplicatewebps(string targetFile, string searchDirectory)
        {
            var duplicates = new List<string>();

            // 检查目标文件是否存在
            if (!File.Exists(targetFile) || Path.GetExtension(targetFile).ToLower() != ".webp")
            {
                throw new ArgumentException("目标文件不存在或不是 webp 格式");
            }

            // 获取目标文件的大小和哈希
            long targetSize = new FileInfo(targetFile).Length;


            // 递归处理子目录
            foreach (string subDir in Directory.GetDirectories(searchDirectory))
            {
                string subDirName = Path.GetFileName(subDir);
                //string destSubDir = Path.Combine(destDir, subDirName);
                // 遍历目录下的所有 webp 文件
                foreach (string file in Directory.EnumerateFiles(subDir, "*.webp", SearchOption.AllDirectories))
                {
                    // 跳过自身
                    if (file.Equals(targetFile, StringComparison.OrdinalIgnoreCase))
                        continue;

                    // 比较文件大小
                    long fileSize = new FileInfo(file).Length;
                    //if (!(fileSize < targetSize+10&&fileSize>targetSize-10))
                    if (fileSize != targetSize)
                        continue;
                    duplicates.Add(file);
                }

            }

            return duplicates;
        }
        public static void SetDesktopToBlack()
        {
            var currentPath = GetWallpaperFromRegistry();
            if (!currentPath.Contains(keyupMusic)) return;

            try
            {
                // 步骤 1: 设置壁纸为空
                SystemParametersInfo(SPI_SETDESKWALLPAPER, 0, "", SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);

                // 步骤 2: 修改注册表设置背景颜色为黑色
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Control Panel\Colors", true))
                {
                    if (key != null)
                    {
                        key.SetValue("Background", "0 0 0"); // RGB黑色
                    }
                }

                // 步骤 3: 设置壁纸样式为居中 (确保纯色显示)
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop", true))
                {
                    if (key != null)
                    {
                        key.SetValue("WallpaperStyle", "0"); // 居中
                        key.SetValue("TileWallpaper", "0");  // 不平铺
                    }
                }

                // 步骤 4: 强制刷新桌面
                SystemParametersInfo(SPI_SETDESKWALLPAPER, 0, "", SPIF_UPDATEINIFILE | SPIF_SENDCHANGE);

                Console2.WriteLine("桌面背景已设置为纯黑色");
            }
            catch (Exception ex)
            {
                Console2.WriteLine($"设置桌面背景时出错: {ex.Message}");
            }
        }
        public static void DeleteDuplicateFiles(string rootDirectory)
        {
            // 用于记录已存在的文件名
            Dictionary<string, string> existingFiles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            try
            {
                // 获取所有文件路径（包括子目录）
                string[] allFiles = Directory.GetFiles(rootDirectory, "*", SearchOption.AllDirectories);

                // 遍历所有文件，按文件名去重
                foreach (string filePath in allFiles)
                {
                    string fileName = Path.GetFileName(filePath);

                    // 检查文件名是否已存在
                    if (existingFiles.ContainsKey(fileName))
                    {
                        Console2.WriteLine($"发现重复文件: {filePath}");
                        Console2.WriteLine($"保留第一个文件: {existingFiles[fileName]}");

                        // 删除重复文件
                        try
                        {
                            //File.Delete(filePath);
                            FileSystem.DeleteFile(filePath, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin
                          );
                            Console2.WriteLine($"已删除: {filePath}");
                        }
                        catch (Exception ex)
                        {
                            Console2.WriteLine($"删除失败: {filePath} - {ex.Message}");
                        }
                    }
                    else
                    {
                        // 记录首次出现的文件名和路径
                        existingFiles.Add(fileName, filePath);
                        Console2.WriteLine($"首次发现文件: {filePath}");
                    }
                }

                Console2.WriteLine($"处理完成，共检查 {allFiles.Length} 个文件，保留 {existingFiles.Count} 个唯一文件");
            }
            catch (Exception ex)
            {
                Console2.WriteLine($"处理过程中发生错误: {ex.Message}");
            }
        }
        private const int SPI_GETDESKWALLPAPER = 0x0073;
        private const int MAX_PATH = 260;
        public static string GetDesktopWallpaperPath()
        {
            StringBuilder wallpaperPath = new StringBuilder(MAX_PATH);
            var result = SystemParametersInfo(SPI_GETDESKWALLPAPER, MAX_PATH, wallpaperPath.ToString(), 0);
            if (result > 0)
                return wallpaperPath.ToString();
            else
                throw new Exception("获取壁纸路径失败");
        }
        public static string GetWallpaperFromRegistry()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop"))
            {
                if (key != null)
                {
                    var wallpaper = key.GetValue("WallPaper") as string;
                    return wallpaper ?? string.Empty;
                }
            }
            return string.Empty;
        }
    }
    // 壁纸样式枚举
    public enum WallpaperStyle
    {
        Centered,  // 居中显示
        Tiled,     // 平铺显示
        Stretched, // 拉伸填充
        Fit,       // 适应屏幕（保持比例）
        Fill,      // 填充屏幕（保持比例，可能裁剪）
        Original   // 原始大小（不拉伸，可能只显示部分）
    }
}