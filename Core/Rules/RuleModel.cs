using System.Text.Encodings.Web;
using System.Text.Json;

namespace keyupMusic4
{
    /// <summary>
    /// 可配置规则集根对象。规则按 Order 升序执行，先命中者生效。
    /// 存放于 log\rules.json，由配置网页（http://127.0.0.1:13000/rules）读写。
    /// </summary>
    public class RuleDocument
    {
        public int Version { get; set; } = 2;
        public List<RuleDefinition> Rules { get; set; } = new List<RuleDefinition>();
    }

    /// <summary>一条"范围 + 触发 + 条件 → 动作"规则。</summary>
    public class RuleDefinition
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N").Substring(0, 8);
        public string Name { get; set; } = "";
        public bool Enabled { get; set; } = true;
        public int Order { get; set; } = 100;
        public ScopeDefinition Scope { get; set; } = new ScopeDefinition();
        public TriggerDefinition Trigger { get; set; } = new TriggerDefinition();
        public List<ConditionDefinition> Conditions { get; set; } = new List<ConditionDefinition>();
        public List<ActionDefinition> Actions { get; set; } = new List<ActionDefinition>();
        /// <summary>命中后是否吞掉原始键鼠事件（true=程序自己处理，不再传给目标窗口）。</summary>
        public bool Consume { get; set; } = true;
    }

    /// <summary>规则的生效范围：进程名 / 窗口标题 / 是否包含桌面。</summary>
    public class ScopeDefinition
    {
        /// <summary>进程名，逗号分隔；支持 * 通配，不区分大小写。留空=任意进程。</summary>
        public string Process { get; set; } = "";
        public bool ProcessRegex { get; set; } = false;
        /// <summary>需要排除的进程，逗号分隔。</summary>
        public string ExcludeProcess { get; set; } = "";
        /// <summary>窗口标题包含的文本。</summary>
        public string Title { get; set; } = "";
        public bool TitleRegex { get; set; } = false;
        /// <summary>Process 留空时，是否把"桌面"也算作匹配范围。</summary>
        public bool IncludeDesktop { get; set; } = true;
    }

    /// <summary>触发源：键盘按键 / 鼠标事件 / 屏幕区域 / 画线手势。</summary>
    public class TriggerDefinition
    {
        /// <summary>key / mouse / region / gesture。</summary>
        public string Kind { get; set; } = "key";
        /// <summary>key: down|up；mouse: click|click_up|click_r|click_r_up|middle|wheel|wheel_h|go|back|move。</summary>
        public string Event { get; set; } = "down";
        /// <summary>按键名，如 F、A、LButton、Ctrl+S（组合用 + 连接）。</summary>
        public string Key { get; set; } = "";
        /// <summary>
        /// 区域：top/bottom/left/right/topLeft/topRight/bottomLeft/bottomRight，
        /// 或 "x1,y1,x2,y2"（0-100 视为屏幕百分比，大于 100 视为像素）。
        /// </summary>
        public string Region { get; set; } = "";
        /// <summary>gesture: Up/Down/Left/Right/Circle。</summary>
        public string Gesture { get; set; } = "";
        /// <summary>滚轮方向：any / up / down。</summary>
        public string WheelDir { get; set; } = "any";
        /// <summary>区域触发是否只在"进入区域"的那一次执行（避免 move 连续触发）。</summary>
        public bool OncePerEnter { get; set; } = true;
    }

    /// <summary>附加条件，全部满足才执行（AND）。</summary>
    public class ConditionDefinition
    {
        /// <summary>fullscreen / desktop / modifier / mouseEdge / pointProcess / process。</summary>
        public string Kind { get; set; } = "";
        /// <summary>
        /// fullscreen: true|false；desktop: true|false；
        /// modifier: ctrl|!ctrl|shift|!shift|alt|!alt|win|!win；
        /// mouseEdge: top|bottom|left|right|topLeft|topRight|bottomLeft|bottomRight；
        /// pointProcess / process: 进程名。
        /// </summary>
        public string Value { get; set; } = "";
        /// <summary>边缘判定容差（像素），用于 mouseEdge。</summary>
        public int Margin { get; set; } = 4;
    }

    /// <summary>动作指令：按 Actions 顺序执行，每条可带前置延时。</summary>
    public class ActionDefinition
    {
        /// <summary>
        /// press/keyDown/keyUp/mouseClick/mouseMove/wheel/go/back/closeWindow/forceClose/hideWindow/
        /// max/min/restore/toggleMax/center/run/notify/media/wallpaperNext/wallpaperPrev/
        /// wallpaperFolderNext/wallpaperFolderPrev/desktopBlack/sleep/builtin
        /// </summary>
        public string Kind { get; set; } = "press";
        /// <summary>参数：按键名 / 坐标 / 进程路径 / 文本 / 毫秒 / 内置动作名。</summary>
        public string Value { get; set; } = "";
        /// <summary>执行本动作前的延时（毫秒）。</summary>
        public int Delay { get; set; } = 0;
    }

    /// <summary>规则 JSON 的统一序列化设置。</summary>
    public static class RuleJson
    {
        public static readonly JsonSerializerOptions Options = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
        };

        public static string Write(RuleDocument doc) => JsonSerializer.Serialize(doc, Options);

        public static RuleDocument Read(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) throw new InvalidDataException("规则内容为空");
            var doc = JsonSerializer.Deserialize<RuleDocument>(json, Options);
            if (doc == null) throw new InvalidDataException("规则内容无法解析");
            doc.Rules ??= new List<RuleDefinition>();
            foreach (var r in doc.Rules)
            {
                r.Scope ??= new ScopeDefinition();
                r.Trigger ??= new TriggerDefinition();
                r.Conditions ??= new List<ConditionDefinition>();
                r.Actions ??= new List<ActionDefinition>();
                if (string.IsNullOrWhiteSpace(r.Id)) r.Id = Guid.NewGuid().ToString("N").Substring(0, 8);
            }
            return doc;
        }
    }
}
