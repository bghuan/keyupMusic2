namespace keyupMusic4
{
    /// <summary>
    /// 规则文件存储：log\rules.json。
    /// 文件被网页或手工修改后，引擎在下一次键鼠事件时自动热载（最多 0.5 秒延迟）。
    /// </summary>
    public static class RuleStore
    {
        public static string DirectoryPath => Path.Combine(Directory.GetCurrentDirectory(), "log");
        public static string FilePath => Path.Combine(DirectoryPath, "rules.json");

        private static RuleDocument _current = new RuleDocument();
        private static DateTime _lastWrite = DateTime.MinValue;
        private static DateTime _lastCheck = DateTime.MinValue;
        private static readonly object _ioLock = new object();
        private static bool _loaded;

        /// <summary>当前生效的规则文档（只读使用，整体替换）。</summary>
        public static RuleDocument Current => _current;

        /// <summary>当前启用的规则快照，按 Order 升序。</summary>
        public static List<RuleDefinition> EnabledRules()
        {
            return _current.Rules
                .Where(r => r.Enabled && r.Actions != null && r.Actions.Count > 0)
                .OrderBy(r => r.Order)
                .ToList();
        }

        /// <summary>懒加载：首次调用读文件，之后每 0.5 秒检查一次文件时间戳。</summary>
        public static bool EnsureLoaded()
        {
            var now = DateTime.Now;
            if (_loaded && (now - _lastCheck).TotalMilliseconds < 500) return _current.Rules.Count > 0;
            _lastCheck = now;

            lock (_ioLock)
            {
                try
                {
                    if (!File.Exists(FilePath))
                    {
                        if (_loaded) return _current.Rules.Count > 0;
                        _loaded = true;
                        SaveDocument(CreateDefaultDocument(), false);
                        return _current.Rules.Count > 0;
                    }

                    var write = File.GetLastWriteTime(FilePath);
                    if (!_loaded || write != _lastWrite)
                    {
                        var json = File.ReadAllText(FilePath);
                        _current = RuleJson.Read(json);
                        _lastWrite = write;
                        _loaded = true;
                    }
                }
                catch (Exception ex)
                {
                    Log.log("RuleStore.EnsureLoaded: " + ex.Message);
                    _loaded = true;
                }
            }

            return _current.Rules.Count > 0;
        }

        /// <summary>返回规则文件的原始 JSON（供网页读取）。</summary>
        public static string GetJson()
        {
            EnsureLoaded();
            try
            {
                if (File.Exists(FilePath)) return File.ReadAllText(FilePath);
            }
            catch (Exception ex)
            {
                Log.log("RuleStore.GetJson: " + ex.Message);
            }
            return RuleJson.Write(_current);
        }

        /// <summary>保存网页提交的 JSON：先校验，再备份旧文件，写盘后立即热载。</summary>
        public static (bool ok, string message) SaveJson(string json)
        {
            RuleDocument doc;
            try
            {
                doc = RuleJson.Read(json);
            }
            catch (Exception ex)
            {
                return (false, "规则格式错误：" + ex.Message);
            }

            foreach (var r in doc.Rules)
            {
                if (string.IsNullOrWhiteSpace(r.Name)) r.Name = "未命名规则";
                if (!new[] { "key", "mouse", "region", "gesture" }.Contains(r.Trigger.Kind ?? ""))
                    return (false, $"规则「{r.Name}」的触发类型无效：{r.Trigger.Kind}");
                if (r.Actions.Count == 0)
                    return (false, $"规则「{r.Name}」没有动作");
            }

            lock (_ioLock)
            {
                try
                {
                    Directory.CreateDirectory(DirectoryPath);
                    if (File.Exists(FilePath))
                        File.Copy(FilePath, FilePath + ".bak", true);
                    File.WriteAllText(FilePath, RuleJson.Write(doc));
                    _current = doc;
                    _lastWrite = File.GetLastWriteTime(FilePath);
                    _lastCheck = DateTime.Now;
                    _loaded = true;
                    return (true, $"已保存 {doc.Rules.Count} 条规则，立即生效");
                }
                catch (Exception ex)
                {
                    return (false, "写入失败：" + ex.Message);
                }
            }
        }

        /// <summary>强制重新读盘（网页"重新加载"按钮）。</summary>
        public static (bool ok, string message) Reload()
        {
            lock (_ioLock)
            {
                try
                {
                    _loaded = false;
                    _lastWrite = DateTime.MinValue;
                    EnsureLoaded();
                    return (true, $"已重新加载 {_current.Rules.Count} 条规则");
                }
                catch (Exception ex)
                {
                    return (false, "重新加载失败：" + ex.Message);
                }
            }
        }

        private static void SaveDocument(RuleDocument doc, bool backup)
        {
            lock (_ioLock)
            {
                _current = doc;
                Directory.CreateDirectory(DirectoryPath);
                if (backup && File.Exists(FilePath))
                    File.Copy(FilePath, FilePath + ".bak", true);
                File.WriteAllText(FilePath, RuleJson.Write(doc));
                _lastWrite = File.GetLastWriteTime(FilePath);
                _lastCheck = DateTime.Now;
                _loaded = true;
            }
        }

        /// <summary>首次运行时写入的示例规则（默认关闭，勾选后立即生效）。</summary>
        private static RuleDocument CreateDefaultDocument()
        {
            var doc = new RuleDocument { Version = 2 };
            doc.Rules.Add(new RuleDefinition
            {
                Name = "示例：Chrome 左键 → F 键",
                Enabled = false,
                Order = 10,
                Scope = new ScopeDefinition { Process = Common.chrome },
                Trigger = new TriggerDefinition { Kind = "mouse", Event = "click" },
                Actions = new List<ActionDefinition>
                {
                    new ActionDefinition { Kind = "press", Value = "F" }
                },
                Consume = true,
            });
            doc.Rules.Add(new RuleDefinition
            {
                Name = "示例：鼠标移到右上角 → 关闭当前窗口",
                Enabled = false,
                Order = 20,
                Scope = new ScopeDefinition { Process = "", IncludeDesktop = false },
                Trigger = new TriggerDefinition { Kind = "region", Region = "topRight" },
                Conditions = new List<ConditionDefinition>
                {
                    new ConditionDefinition { Kind = "fullscreen", Value = "false" }
                },
                Actions = new List<ActionDefinition>
                {
                    new ActionDefinition { Kind = "closeWindow" }
                },
                Consume = false,
            });
            doc.Rules.Add(new RuleDefinition
            {
                Name = "示例：滚轮在屏幕右边缘 → 音量加/减",
                Enabled = false,
                Order = 30,
                Scope = new ScopeDefinition { Process = Common.chrome },
                Trigger = new TriggerDefinition { Kind = "mouse", Event = "wheel" },
                Conditions = new List<ConditionDefinition>
                {
                    new ConditionDefinition { Kind = "mouseEdge", Value = "right", Margin = 8 }
                },
                Actions = new List<ActionDefinition>
                {
                    new ActionDefinition { Kind = "builtin", Value = "volumeUp" }
                },
                Consume = true,
            });
            return doc;
        }
    }
}
