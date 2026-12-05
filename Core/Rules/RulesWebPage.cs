namespace keyupMusic4
{
    /// <summary>
    /// 规则配置网页（单文件，内嵌在程序里，无需额外部署）。
    /// 浏览器访问 http://127.0.0.1:13000/rules 使用。
    /// </summary>
    public static class RulesWebPage
    {
        public const string Html = """
<!DOCTYPE html>
<html lang="zh-CN">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>keyupMusic4 规则配置</title>
<style>
:root{--bg:#f6f6f3;--panel:#fff;--line:#e2e1da;--ink:#1a1b1c;--sub:#5f6670;--blue:#3f6596;--green:#35705a;--orange:#9a6a2f;--red:#a14e50;}
*{box-sizing:border-box}
body{margin:0;background:var(--bg);color:var(--ink);font:14px/1.5 "Microsoft YaHei",system-ui,sans-serif}
header{position:sticky;top:0;z-index:5;background:#fff;border-bottom:1px solid var(--line);padding:10px 16px}
h1{font-size:16px;margin:0 0 8px;display:flex;align-items:center;gap:8px}
h1 small{font-weight:400;color:var(--sub);font-size:12px}
.bar{display:flex;flex-wrap:wrap;gap:8px;align-items:center}
.bar input,.bar select{height:30px;border:1px solid var(--line);border-radius:6px;padding:0 8px;background:#fff;font-size:13px}
.bar button{height:30px;border:1px solid var(--line);border-radius:6px;background:#fff;padding:0 10px;cursor:pointer;font-size:13px}
.bar button.primary{background:var(--blue);color:#fff;border-color:var(--blue)}
.bar button:hover{filter:brightness(.96)}
#status{font-size:12px;color:var(--sub);margin-left:auto}
main{display:flex;gap:12px;align-items:flex-start;padding:12px 16px 60px}
aside{width:238px;flex:0 0 238px;position:sticky;top:86px}
.group{background:var(--panel);border:1px solid var(--line);border-radius:8px;padding:8px;margin-bottom:10px}
.group h3{margin:2px 0 8px;font-size:12px;color:var(--sub);font-weight:600;letter-spacing:.5px}
.pal{display:flex;flex-wrap:wrap;gap:6px}
.pal .chip{cursor:grab;user-select:none;border-style:dashed}
#rules{flex:1;min-width:0;display:flex;flex-direction:column;gap:10px}
.empty{color:var(--sub);text-align:center;padding:40px 0;border:1px dashed var(--line);border-radius:8px}
.card{background:var(--panel);border:1px solid var(--line);border-radius:10px;overflow:hidden}
.card.off{opacity:.62}
.card.over{outline:2px solid var(--blue);outline-offset:-2px}
.head{display:flex;align-items:center;gap:8px;padding:8px 10px;background:#fbfbf9;border-bottom:1px solid var(--line)}
.grip{cursor:grab;color:var(--sub);letter-spacing:-1px;padding:0 2px}
.head input.name{flex:1;min-width:80px;border:1px solid transparent;background:transparent;font-weight:600;font-size:14px;height:28px;border-radius:4px;padding:0 6px}
.head input.name:hover,.head input.name:focus{border-color:var(--line);background:#fff;outline:none}
.head .sw{display:flex;align-items:center;gap:4px;font-size:12px;color:var(--sub);white-space:nowrap}
.head button{border:1px solid var(--line);background:#fff;border-radius:5px;height:26px;padding:0 8px;cursor:pointer;font-size:12px}
.head button.danger{color:var(--red)}
.body{padding:10px}
.scope{display:flex;flex-wrap:wrap;gap:10px;align-items:center;margin-bottom:8px;font-size:12px;color:var(--sub)}
.scope input[type=text]{height:26px;border:1px solid var(--line);border-radius:5px;padding:0 6px;width:150px;font-size:12px}
.slot{border:1px dashed var(--line);border-radius:7px;padding:6px;margin-top:6px;min-height:38px;display:flex;flex-wrap:wrap;gap:6px;align-items:center;background:#fcfcfa}
.slot.over{border-color:var(--blue);background:#eef3fa}
.slot .hint{color:#9aa0a8;font-size:12px}
.chip{display:inline-flex;align-items:center;gap:5px;border:1px solid var(--line);border-radius:999px;padding:3px 9px;font-size:12px;background:#fff;cursor:pointer}
.chip.trigger{border-color:#b8c8e0;background:#eef3fa;color:var(--blue)}
.chip.action{border-color:#bcd6c8;background:#eef6f1;color:var(--green)}
.chip.condition{border-color:#e2cfae;background:#faf4e8;color:var(--orange)}
.chip .x{border:none;background:transparent;color:inherit;cursor:pointer;font-size:14px;line-height:1;padding:0 0 0 2px;opacity:.55}
.chip .x:hover{opacity:1}
.chip .d{color:#9aa0a8}
.modal{position:fixed;inset:0;background:rgba(20,22,24,.38);display:flex;align-items:center;justify-content:center;z-index:20}
.modal.hidden{display:none}
.box{background:#fff;border-radius:10px;width:min(520px,92vw);max-height:86vh;overflow:auto;padding:14px 16px}
.box h3{margin:0 0 10px;font-size:15px}
.field{margin-bottom:10px}
.field label{display:block;font-size:12px;color:var(--sub);margin-bottom:4px}
.field input,.field select,.field textarea{width:100%;height:30px;border:1px solid var(--line);border-radius:6px;padding:0 8px;font-size:13px;background:#fff}
.field input[readonly]{background:#f3f3f0;color:var(--sub)}
.foot{display:flex;justify-content:flex-end;gap:8px;margin-top:14px}
.foot button{height:32px;padding:0 14px;border-radius:6px;border:1px solid var(--line);background:#fff;cursor:pointer}
.foot button.primary{background:var(--blue);color:#fff;border-color:var(--blue)}
#toast{position:fixed;left:50%;bottom:24px;transform:translateX(-50%);background:#1f2937;color:#fff;padding:8px 14px;border-radius:8px;font-size:13px;opacity:0;transition:.2s;pointer-events:none;z-index:30}
#toast.show{opacity:1}
@media (max-width:820px){
 main{flex-direction:column}
 aside{position:static;width:100%;flex:auto}
}
</style>
</head>
<body>
<header>
  <h1>keyupMusic4 规则配置 <small>拖拽左侧积木到卡片：程序 + 输入 → 动作</small></h1>
  <div class="bar">
    <input id="newProc" list="procOptions" placeholder="新规则默认程序，如 chrome（可空）" style="width:230px">
    <datalist id="procOptions"></datalist>
    <button id="btnNew" class="primary">+ 新建规则</button>
    <button id="btnSave" class="primary">保存并生效</button>
    <button id="btnReload">重新加载</button>
    <button id="btnExport">导出 JSON</button>
    <label style="font-size:12px;color:#5f6670">导入
      <input id="fileImport" type="file" accept="application/json" style="width:190px;height:30px">
    </label>
    <span id="status">就绪</span>
  </div>
</header>
<main>
  <aside>
    <div class="group"><h3>触发（拖到触发槽）</h3><div class="pal" id="palTrigger"></div></div>
    <div class="group"><h3>动作（拖到动作区，可排序）</h3><div class="pal" id="palAction"></div></div>
    <div class="group"><h3>条件（拖到条件区）</h3><div class="pal" id="palCondition"></div></div>
  </aside>
  <section id="rules"></section>
</main>

<div id="modal" class="modal hidden">
  <div class="box">
    <h3 id="mTitle">编辑</h3>
    <div id="mBody"></div>
    <div class="foot"><button id="mCancel">取消</button><button id="mOk" class="primary">确定</button></div>
  </div>
</div>
<div id="toast"></div>

<script>
const CATALOG = {
  trigger: [
    {key:'keydown', label:'键盘按下', tpl:{Kind:'key',Event:'down',Key:'F',Region:'',Gesture:'',WheelDir:'any',OncePerEnter:true}},
    {key:'keyup', label:'键盘抬起', tpl:{Kind:'key',Event:'up',Key:'F'}},
    {key:'lclick', label:'左键按下', tpl:{Kind:'mouse',Event:'click'}},
    {key:'lclickup', label:'左键抬起', tpl:{Kind:'mouse',Event:'click_up'}},
    {key:'rclick', label:'右键按下', tpl:{Kind:'mouse',Event:'click_r'}},
    {key:'rclickup', label:'右键抬起', tpl:{Kind:'mouse',Event:'click_r_up'}},
    {key:'middle', label:'中键', tpl:{Kind:'mouse',Event:'middle'}},
    {key:'wheelup', label:'滚轮上', tpl:{Kind:'mouse',Event:'wheel',WheelDir:'up'}},
    {key:'wheeldown', label:'滚轮下', tpl:{Kind:'mouse',Event:'wheel',WheelDir:'down'}},
    {key:'go', label:'侧键前进', tpl:{Kind:'mouse',Event:'go'}},
    {key:'back', label:'侧键后退', tpl:{Kind:'mouse',Event:'back'}},
    {key:'edgeTop', label:'屏幕顶边', tpl:{Kind:'region',Region:'top',OncePerEnter:true}},
    {key:'edgeBottom', label:'屏幕底边', tpl:{Kind:'region',Region:'bottom',OncePerEnter:true}},
    {key:'edgeLeft', label:'屏幕左边', tpl:{Kind:'region',Region:'left',OncePerEnter:true}},
    {key:'edgeRight', label:'屏幕右边', tpl:{Kind:'region',Region:'right',OncePerEnter:true}},
    {key:'cornerTL', label:'左上角', tpl:{Kind:'region',Region:'topLeft',OncePerEnter:true}},
    {key:'cornerTR', label:'右上角', tpl:{Kind:'region',Region:'topRight',OncePerEnter:true}},
    {key:'cornerBL', label:'左下角', tpl:{Kind:'region',Region:'bottomLeft',OncePerEnter:true}},
    {key:'cornerBR', label:'右下角', tpl:{Kind:'region',Region:'bottomRight',OncePerEnter:true}},
    {key:'gestureUp', label:'画线向上', tpl:{Kind:'gesture',Gesture:'Up'}},
    {key:'gestureDown', label:'画线向下', tpl:{Kind:'gesture',Gesture:'Down'}},
    {key:'gestureLeft', label:'画线向左', tpl:{Kind:'gesture',Gesture:'Left'}},
    {key:'gestureRight', label:'画线向右', tpl:{Kind:'gesture',Gesture:'Right'}}
  ],
  action: [
    {key:'press', label:'按键', tpl:{Kind:'press',Value:'F',Delay:0}},
    {key:'pressCombo', label:'组合键', tpl:{Kind:'press',Value:'Ctrl+Shift+B',Delay:0}},
    {key:'mouseLeft', label:'鼠标左键', tpl:{Kind:'mouseClick',Value:'left'}},
    {key:'mouseRight', label:'鼠标右键', tpl:{Kind:'mouseClick',Value:'right'}},
    {key:'mouseMiddle', label:'鼠标中键', tpl:{Kind:'mouseClick',Value:'middle'}},
    {key:'mouseMoveCenter', label:'鼠标到屏幕中心', tpl:{Kind:'mouseMove',Value:'center'}},
    {key:'wheel', label:'滚轮', tpl:{Kind:'wheel',Value:'1'}},
    {key:'go', label:'侧键前进', tpl:{Kind:'go'}},
    {key:'back', label:'侧键后退', tpl:{Kind:'back'}},
    {key:'closeWindow', label:'关闭当前窗口', tpl:{Kind:'closeWindow'}},
    {key:'forceClose', label:'强杀当前进程', tpl:{Kind:'forceClose'}},
    {key:'hideWindow', label:'隐藏当前窗口', tpl:{Kind:'hideWindow'}},
    {key:'max', label:'最大化', tpl:{Kind:'max'}},
    {key:'min', label:'最小化', tpl:{Kind:'min'}},
    {key:'toggleMax', label:'最大化/还原', tpl:{Kind:'toggleMax'}},
    {key:'center', label:'窗口居中', tpl:{Kind:'center'}},
    {key:'run', label:'运行程序', tpl:{Kind:'run',Value:'notepad.exe'}},
    {key:'notify', label:'气泡提示', tpl:{Kind:'notify',Value:'已触发'}},
    {key:'media', label:'媒体控制', tpl:{Kind:'media',Value:'play'}},
    {key:'wallNext', label:'下一张壁纸', tpl:{Kind:'wallpaperNext'}},
    {key:'wallPrev', label:'上一张壁纸', tpl:{Kind:'wallpaperPrev'}},
    {key:'wallFolderNext', label:'下一个壁纸文件夹', tpl:{Kind:'wallpaperFolderNext'}},
    {key:'wallFolderPrev', label:'上一个壁纸文件夹', tpl:{Kind:'wallpaperFolderPrev'}},
    {key:'desktopBlack', label:'清屏/黑屏', tpl:{Kind:'desktopBlack'}},
    {key:'sleep', label:'延时(ms)', tpl:{Kind:'sleep',Value:'300'}},
    {key:'altab', label:'Alt+Tab', tpl:{Kind:'builtin',Value:'altab'}},
    {key:'altshiftab', label:'Shift+Alt+Tab', tpl:{Kind:'builtin',Value:'altshiftab'}},
    {key:'wind', label:'Win+D', tpl:{Kind:'builtin',Value:'wind'}},
    {key:'screenshot', label:'截图到剪贴板', tpl:{Kind:'builtin',Value:'screenshot'}},
    {key:'copycolor', label:'取色', tpl:{Kind:'builtin',Value:'copycolor'}},
    {key:'chromeui', label:'Chrome 界面隐藏/显示', tpl:{Kind:'builtin',Value:'chromeui'}},
    {key:'lock', label:'锁屏', tpl:{Kind:'builtin',Value:'lock'}}
  ],
  condition: [
    {key:'fullscreen', label:'全屏时', tpl:{Kind:'fullscreen',Value:'true'}},
    {key:'notfullscreen', label:'非全屏', tpl:{Kind:'fullscreen',Value:'false'}},
    {key:'desktop', label:'在桌面', tpl:{Kind:'desktop',Value:'true'}},
    {key:'notdesktop', label:'不在桌面', tpl:{Kind:'desktop',Value:'false'}},
    {key:'ctrl', label:'按住 Ctrl', tpl:{Kind:'modifier',Value:'ctrl'}},
    {key:'noctrl', label:'未按 Ctrl', tpl:{Kind:'modifier',Value:'!ctrl'}},
    {key:'shift', label:'按住 Shift', tpl:{Kind:'modifier',Value:'shift'}},
    {key:'alt', label:'按住 Alt', tpl:{Kind:'modifier',Value:'alt'}},
    {key:'edgeBottom', label:'鼠标在底边', tpl:{Kind:'mouseEdge',Value:'bottom',Margin:8}},
    {key:'edgeRight', label:'鼠标在右边', tpl:{Kind:'mouseEdge',Value:'right',Margin:8}},
    {key:'edgeTop', label:'鼠标在顶边', tpl:{Kind:'mouseEdge',Value:'top',Margin:8}},
    {key:'pointProcess', label:'鼠标处进程', tpl:{Kind:'pointProcess',Value:'explorer'}}
  ]
};

const ACTION_LABEL = {press:'按键',mouseClick:'鼠标',mouseMove:'移动鼠标',wheel:'滚轮',go:'前进',back:'后退',
 closeWindow:'关闭窗口',forceClose:'强杀进程',hideWindow:'隐藏窗口',max:'最大化',min:'最小化',toggleMax:'最大化/还原',
 center:'窗口居中',run:'运行',notify:'提示',media:'媒体',wallpaperNext:'下一张壁纸',wallpaperPrev:'上一张壁纸',
 wallpaperFolderNext:'下个壁纸夹',wallpaperFolderPrev:'上个壁纸夹',desktopBlack:'清屏',sleep:'延时',builtin:'内置'};

let state = {Version:2, Rules:[]};
let dragPayload = null;

const $ = s => document.querySelector(s);
const esc = s => String(s==null?'':s).replace(/&/g,'&amp;').replace(/</g,'&lt;').replace(/>/g,'&gt;').replace(/"/g,'&quot;');
const uid = () => Math.random().toString(36).slice(2,10);
const clone = o => JSON.parse(JSON.stringify(o));

function toast(msg){ const t=$('#toast'); t.textContent=msg; t.classList.add('show'); clearTimeout(t._h); t._h=setTimeout(()=>t.classList.remove('show'),2600); }
function setStatus(msg){ $('#status').textContent = msg; }

function normalize(){
  state.Rules = state.Rules || [];
  state.Rules.forEach((r,i)=>{
    r.Id = r.Id || uid();
    r.Name = r.Name || ('规则 ' + (i+1));
    r.Enabled = r.Enabled !== false;
    r.Order = Number(r.Order) || (i+1)*10;
    r.Consume = r.Consume !== false;
    r.Scope = Object.assign({Process:'',ExcludeProcess:'',Title:'',ProcessRegex:false,TitleRegex:false,IncludeDesktop:true}, r.Scope||{});
    r.Trigger = Object.assign({Kind:'key',Event:'down',Key:'F',Region:'',Gesture:'',WheelDir:'any',OncePerEnter:true}, r.Trigger||{});
    r.Conditions = r.Conditions || [];
    r.Actions = r.Actions || [];
  });
  state.Rules.sort((a,b)=>a.Order-b.Order);
  state.Rules.forEach((r,i)=>r.Order=(i+1)*10);
}

function triggerLabel(t){
  if(!t) return '';
  if(t.Kind==='key') return '键盘' + (t.Event==='up'?'抬起':'按下') + ' ' + (t.Key||'?');
  if(t.Kind==='mouse'){
    const m={click:'左键按下',click_up:'左键抬起',click_r:'右键按下',click_r_up:'右键抬起',middle:'中键',middle_up:'中键抬起',wheel:'滚轮',wheel_h:'横向滚轮',go:'侧键前进',back:'侧键后退'};
    let s='鼠标 ' + (m[t.Event]||t.Event);
    if(t.Event==='wheel' && t.WheelDir && t.WheelDir!=='any') s += (t.WheelDir==='up'?' ↑':' ↓');
    return s;
  }
  if(t.Kind==='region'){
    const r={top:'屏幕顶边',bottom:'屏幕底边',left:'屏幕左边',right:'屏幕右边',topLeft:'左上角',topRight:'右上角',bottomLeft:'左下角',bottomRight:'右下角'};
    return '区域 ' + (r[t.Region]||t.Region);
  }
  if(t.Kind==='gesture'){
    const g={Up:'向上',Down:'向下',Left:'向左',Right:'向右',Circle:'画圈'};
    return '画线 ' + (g[t.Gesture]||t.Gesture);
  }
  return t.Kind;
}

function condLabel(c){
  const k=c.Kind;
  if(k==='fullscreen') return c.Value==='true'?'全屏时':'非全屏';
  if(k==='desktop') return c.Value==='true'?'在桌面':'不在桌面';
  if(k==='modifier') return ({ctrl:'按住Ctrl','!ctrl':'未按Ctrl',shift:'按住Shift','!shift':'未按Shift',alt:'按住Alt','!alt':'未按Alt',win:'按住Win','!win':'未按Win'})[c.Value]||c.Value;
  if(k==='mouseEdge') return '鼠标在' + ({top:'顶边',bottom:'底边',left:'左边',right:'右边'})[c.Value] + ' ±' + (c.Margin||4);
  if(k==='pointProcess') return '鼠标处=' + c.Value;
  if(k==='process') return '进程=' + c.Value;
  return k;
}

function actionLabel(a){
  let base = ACTION_LABEL[a.Kind] || a.Kind;
  if(a.Kind==='builtin') base = '内置 ' + a.Value;
  else if(a.Kind==='media') base = '媒体 ' + a.Value;
  else if(['press','mouseClick','mouseMove','wheel','run','notify','sleep'].includes(a.Kind) && a.Value) base += ' ' + a.Value;
  if(a.Delay>0) base += ' (+' + a.Delay + 'ms)';
  return base;
}

function card(r,i){
  const t = r.Trigger && r.Trigger.Kind ? '<span class="chip trigger" data-edit="trigger" data-id="'+r.Id+'">'+esc(triggerLabel(r.Trigger))+'</span>' : '<span class="hint">把左侧「触发」拖到这里（只能一个）</span>';
  const conds = r.Conditions.length ? r.Conditions.map((c,j)=>'<span class="chip condition" data-edit="condition" data-id="'+r.Id+'" data-idx="'+j+'">'+esc(condLabel(c))+'<button class="x" data-del="condition" data-id="'+r.Id+'" data-idx="'+j+'">×</button></span>').join('') : '<span class="hint">可选：拖入条件（全部满足才执行）</span>';
  const acts = r.Actions.length ? r.Actions.map((a,j)=>'<span class="chip action" draggable="true" data-drag="action" data-id="'+r.Id+'" data-idx="'+j+'" data-edit="action" data-eid="'+r.Id+'" data-eidx="'+j+'">'+esc(actionLabel(a))+'<button class="x" data-del="action" data-id="'+r.Id+'" data-idx="'+j+'">×</button></span>').join('') : '<span class="hint">把左侧「动作」拖到这里，可拖多个并左右拖动排序</span>';
  return `
  <div class="card ${r.Enabled?'':'off'}" data-card="${r.Id}">
    <div class="head">
      <span class="grip" draggable="true" data-drag="rule" data-id="${r.Id}">⋮⋮</span>
      <input class="name" data-path="Name" data-id="${r.Id}" value="${esc(r.Name)}">
      <label class="sw"><input type="checkbox" data-path="Enabled" data-id="${r.Id}" ${r.Enabled?'checked':''}>启用</label>
      <label class="sw"><input type="checkbox" data-path="Consume" data-id="${r.Id}" ${r.Consume?'checked':''}>吞事件</label>
      <button data-act="test" data-id="${r.Id}">测试</button>
      <button data-act="dup" data-id="${r.Id}">复制</button>
      <button class="danger" data-act="del" data-id="${r.Id}">删除</button>
    </div>
    <div class="body">
      <div class="scope">
        <span>程序</span><input type="text" data-path="Scope.Process" data-id="${r.Id}" value="${esc(r.Scope.Process)}" placeholder="chrome 或 chrome,msedge（空=任意）">
        <span>标题含</span><input type="text" data-path="Scope.Title" data-id="${r.Id}" value="${esc(r.Scope.Title)}" placeholder="可空">
        <label class="sw"><input type="checkbox" data-path="Scope.IncludeDesktop" data-id="${r.Id}" ${r.Scope.IncludeDesktop?'checked':''}>含桌面</label>
      </div>
      <div class="slot" data-drop="trigger" data-id="${r.Id}">${t}</div>
      <div class="slot" data-drop="condition" data-id="${r.Id}">${conds}</div>
      <div class="slot" data-drop="action" data-id="${r.Id}">${acts}</div>
    </div>
  </div>`;
}

function render(){
  $('#rules').innerHTML = state.Rules.length ? state.Rules.map(card).join('') : '<div class="empty">还没有规则，点左上角「+ 新建规则」，或先拖一个触发积木到新卡片</div>';
  setStatus(`共 ${state.Rules.length} 条，启用 ${state.Rules.filter(r=>r.Enabled).length} 条`);
}

function ruleById(id){ return state.Rules.find(r=>r.Id===id); }

// ---------- 拖拽 ----------
function payload(e){ try { return JSON.parse(e.dataTransfer.getData('text/plain')||'null'); } catch { return null; } }

document.getElementById('palTrigger').innerHTML = CATALOG.trigger.map(c=>`<span class="chip trigger" draggable="true" data-pal="trigger" data-key="${c.key}">${c.label}</span>`).join('');
document.getElementById('palAction').innerHTML = CATALOG.action.map(c=>`<span class="chip action" draggable="true" data-pal="action" data-key="${c.key}">${c.label}</span>`).join('');
document.getElementById('palCondition').innerHTML = CATALOG.condition.map(c=>`<span class="chip condition" draggable="true" data-pal="condition" data-key="${c.key}">${c.label}</span>`).join('');

function findCatalog(cat,key){ return CATALOG[cat].find(c=>c.key===key); }

document.addEventListener('dragstart', e=>{
  const pal = e.target.closest('[data-pal]');
  const act = e.target.closest('[data-drag="action"]');
  const rule = e.target.closest('[data-drag="rule"]');
  if(pal){ dragPayload={t:'palette',cat:pal.dataset.pal,key:pal.dataset.key}; }
  else if(act && act.dataset.drag==='action'){ dragPayload={t:'action',id:act.dataset.id,idx:Number(act.dataset.idx)}; }
  else if(rule){ dragPayload={t:'rule',id:rule.dataset.id}; }
  else { dragPayload=null; return; }
  try{ e.dataTransfer.effectAllowed='copyMove'; e.dataTransfer.setData('text/plain', JSON.stringify(dragPayload)); }catch{}
});

document.addEventListener('dragover', e=>{
  const slot = e.target.closest('[data-drop]');
  if(slot){ e.preventDefault(); slot.classList.add('over'); }
  else if(e.target.closest('[data-card]') && dragPayload && dragPayload.t==='rule'){ e.preventDefault(); }
});

document.addEventListener('dragleave', e=>{
  const slot = e.target.closest('[data-drop]');
  if(slot) slot.classList.remove('over');
});

document.addEventListener('dragend', ()=>{
  document.querySelectorAll('.slot.over').forEach(x=>x.classList.remove('over'));
});

document.addEventListener('drop', e=>{
  const slot = e.target.closest('[data-drop]');
  const p = payload(e) || dragPayload;
  document.querySelectorAll('.slot.over').forEach(x=>x.classList.remove('over'));
  if(!p) return;

  if(p.t==='rule'){
    const targetCard = e.target.closest('[data-card]');
    if(!targetCard) return;
    e.preventDefault();
    const from = state.Rules.findIndex(r=>r.Id===p.id);
    const to = state.Rules.findIndex(r=>r.Id===targetCard.dataset.card);
    if(from<0||to<0||from===to) return;
    const [item] = state.Rules.splice(from,1);
    state.Rules.splice(to,0,item);
    normalize(); render(); return;
  }

  if(!slot) return;
  e.preventDefault();
  const rule = ruleById(slot.dataset.id);
  if(!rule) return;
  const drop = slot.dataset.drop;

  if(p.t==='palette'){
    const c = findCatalog(p.cat,p.key); if(!c) return;
    if(p.cat==='trigger' && drop==='trigger'){ rule.Trigger = clone(c.tpl); render(); }
    else if(p.cat==='action' && drop==='action'){ rule.Actions.push(clone(c.tpl)); render(); }
    else if(p.cat==='condition' && drop==='condition'){ rule.Conditions.push(clone(c.tpl)); render(); }
    return;
  }

  if(p.t==='action' && drop==='action'){
    const src = ruleById(p.id); if(!src) return;
    const item = src.Actions[p.idx]; if(!item) return;
    const chip = e.target.closest('[data-drag="action"]');
    let to = rule.Actions.length;
    if(chip && chip.dataset.id===rule.Id) to = Number(chip.dataset.idx);
    src.Actions.splice(p.idx,1);
    if(src.Id!==rule.Id && p.idx < to) to--;
    to = Math.max(0, Math.min(to, rule.Actions.length));
    rule.Actions.splice(to,0,item);
    render();
  }
});

// ---------- 点击：删除 / 复制 / 测试 / 编辑 ----------
document.addEventListener('click', e=>{
  const del = e.target.closest('[data-del]');
  if(del){
    const rule = ruleById(del.dataset.id); if(!rule) return;
    const idx = Number(del.dataset.idx);
    if(del.dataset.del==='action') rule.Actions.splice(idx,1);
    else rule.Conditions.splice(idx,1);
    render(); return;
  }
  const btn = e.target.closest('[data-act]');
  if(btn){
    const rule = ruleById(btn.dataset.id); if(!rule) return;
    if(btn.dataset.act==='del'){ if(confirm('删除规则「'+rule.Name+'」？')){ state.Rules = state.Rules.filter(r=>r.Id!==rule.Id); normalize(); render(); } }
    if(btn.dataset.act==='dup'){ const c=clone(rule); c.Id=uid(); c.Name=rule.Name+' 副本'; state.Rules.push(c); normalize(); render(); }
    if(btn.dataset.act==='test'){ testRule(rule); }
    return;
  }
  const edit = e.target.closest('[data-edit]');
  if(edit && !e.target.closest('[data-del]')){
    const rule = ruleById(edit.dataset.id); if(!rule) return;
    if(edit.dataset.edit==='trigger') editTrigger(rule);
    else if(edit.dataset.edit==='action') editAction(rule, Number(edit.dataset.eidx));
    else if(edit.dataset.edit==='condition') editCondition(rule, Number(edit.dataset.idx));
  }
});

// ---------- 表单字段 ----------
document.addEventListener('input', e=>{
  const el = e.target.closest('[data-path]'); if(!el) return;
  const rule = ruleById(el.dataset.id); if(!rule) return;
  setPath(rule, el.dataset.path, el.type==='checkbox'? el.checked : el.value);
});
document.addEventListener('change', e=>{
  const el = e.target.closest('[data-path]'); if(!el) return;
  const rule = ruleById(el.dataset.id); if(!rule) return;
  setPath(rule, el.dataset.path, el.type==='checkbox'? el.checked : el.value);
});

function setPath(obj, path, val){
  const parts = path.split('.');
  let o = obj;
  for(let i=0;i<parts.length-1;i++){ o = o[parts[i]] = o[parts[i]] || {}; }
  o[parts[parts.length-1]] = val;
}

// ---------- 模态编辑 ----------
let modalSave = null;
function openModal(title, fields, obj, onSave){
  $('#mTitle').textContent = title;
  $('#mBody').innerHTML = fields.map(f=>{
    if(f.type==='select'){
      return `<div class="field"><label>${f.label}</label><select data-k="${f.k}">${f.options.map(o=>`<option value="${esc(o)}" ${String(obj[f.k])===String(o)?'selected':''}>${esc(o)}</option>`).join('')}</select></div>`;
    }
    return `<div class="field"><label>${f.label}</label><input data-k="${f.k}" type="${f.type||'text'}" value="${esc(obj[f.k])}" ${f.readonly?'readonly':''}></div>`;
  }).join('');
  modalSave = ()=>{
    const data = {};
    $('#mBody').querySelectorAll('[data-k]').forEach(el=>{
      const k = el.dataset.k;
      data[k] = el.type==='number' ? Number(el.value) : el.value;
    });
    onSave(data);
    $('#modal').classList.add('hidden');
  };
  $('#modal').classList.remove('hidden');
}
$('#mCancel').onclick = ()=>{ $('#modal').classList.add('hidden'); };
$('#mOk').onclick = ()=>{ if(modalSave) modalSave(); };
$('#modal').onclick = e=>{ if(e.target.id==='modal') $('#modal').classList.add('hidden'); };

function editAction(rule, idx){
  const a = rule.Actions[idx]; if(!a) return;
  openModal('编辑动作：'+actionLabel(a), [
    {k:'Value', label:'参数（按键名/坐标/进程/文本/数值）'},
    {k:'Delay', label:'执行前延时(ms)', type:'number'}
  ], a, d=>{ a.Value=d.Value; a.Delay=Number(d.Delay)||0; render(); });
}

function editCondition(rule, idx){
  const c = rule.Conditions[idx]; if(!c) return;
  openModal('编辑条件：'+condLabel(c), [
    {k:'Value', label:'值（true/false、ctrl/!ctrl、边名、进程名）'},
    {k:'Margin', label:'边缘容差(px)', type:'number'}
  ], c, d=>{ c.Value=d.Value; c.Margin=Number(d.Margin)||0; render(); });
}

function editTrigger(rule){
  const t = rule.Trigger;
  if(t.Kind==='key'){
    openModal('编辑触发：键盘', [
      {k:'Event', label:'时机', type:'select', options:['down','up']},
      {k:'Key', label:'按键（F、A、LButton、Ctrl+S）'}
    ], t, d=>{ t.Event=d.Event; t.Key=d.Key; render(); });
  } else if(t.Kind==='mouse'){
    openModal('编辑触发：鼠标', [
      {k:'Event', label:'事件', type:'select', options:['click','click_up','click_r','click_r_up','middle','middle_up','wheel','wheel_h','go','back']},
      {k:'WheelDir', label:'滚轮方向（wheel 时生效）', type:'select', options:['any','up','down']}
    ], t, d=>{ t.Event=d.Event; t.WheelDir=d.WheelDir; render(); });
  } else if(t.Kind==='region'){
    openModal('编辑触发：屏幕区域', [
      {k:'Region', label:'区域（top/bottom/left/right/topLeft/topRight/bottomLeft/bottomRight，或 x1,y1,x2,y2 百分比）'},
      {k:'OncePerEnter', label:'只在进入时触发一次（true/false）'}
    ], t, d=>{ t.Region=d.Region; t.OncePerEnter=(String(d.OncePerEnter)!=='false'); render(); });
  } else if(t.Kind==='gesture'){
    openModal('编辑触发：画线手势', [
      {k:'Gesture', label:'方向', type:'select', options:['Up','Down','Left','Right','Circle']}
    ], t, d=>{ t.Gesture=d.Gesture; render(); });
  }
}

async function testRule(rule){
  try{
    const r = await fetch('/api/test',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(rule)});
    const j = await r.json();
    toast(j.message || '已执行');
  }catch(err){ toast('测试失败：'+err); }
}

// ---------- 读写 ----------
async function load(){
  try{
    const r = await fetch('/api/rules');
    const j = await r.json();
    state = j && j.Rules ? j : {Version:2, Rules:[]};
    normalize(); render();
    setStatus(`已载入 ${state.Rules.length} 条规则`);
  }catch(err){ toast('读取规则失败：'+err); }
}

async function save(){
  normalize();
  state.Rules.sort((a,b)=>a.Order-b.Order);
  state.Rules.forEach((r,i)=>r.Order=(i+1)*10);
  try{
    const r = await fetch('/api/rules',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(state)});
    const j = await r.json();
    toast(j.message);
    if(j.ok) load();
  }catch(err){ toast('保存失败：'+err); }
}

async function loadProcesses(){
  try{
    const list = await (await fetch('/api/processes')).json();
    $('#procOptions').innerHTML = list.map(p=>`<option value="${esc(p)}">`).join('');
  }catch{}
}

// ---------- 顶部按钮 ----------
$('#btnNew').onclick = ()=>{
  const p = $('#newProc').value.trim();
  const n = state.Rules.length + 1;
  state.Rules.push({
    Id: uid(), Name: '规则 ' + n, Enabled: true, Order: n*10,
    Scope: {Process:p, ExcludeProcess:'', Title:'', ProcessRegex:false, TitleRegex:false, IncludeDesktop:true},
    Trigger: {Kind:'key', Event:'down', Key:'F', Region:'', Gesture:'', WheelDir:'any', OncePerEnter:true},
    Conditions: [], Actions: [{Kind:'press', Value:'F', Delay:0}], Consume: true
  });
  normalize(); render();
  setStatus('已新建规则，拖动作到它的动作区');
};
$('#btnSave').onclick = save;
$('#btnReload').onclick = async ()=>{ try{ const r=await fetch('/api/reload'); const j=await r.json(); toast(j.message); }catch{} load(); };
$('#btnExport').onclick = ()=>{
  const blob = new Blob([JSON.stringify(state,null,2)],{type:'application/json'});
  const a = document.createElement('a');
  a.href = URL.createObjectURL(blob); a.download = 'keyupMusic4-rules.json'; a.click();
  setTimeout(()=>URL.revokeObjectURL(a.href),1000);
};
$('#fileImport').onchange = async e=>{
  const f = e.target.files[0]; if(!f) return;
  try{
    const text = await f.text();
    const j = JSON.parse(text);
    state = j.Rules ? j : {Version:2, Rules:j};
    normalize(); render(); toast('已导入，记得点「保存并生效」');
  }catch(err){ toast('导入失败：'+err); }
  e.target.value='';
};

if(location.protocol==='file:'){ setStatus('离线模式：拖拽编辑后点「导出 JSON」，覆盖 log\\rules.json 即可生效'); }
load(); loadProcesses();
</script>
</body>
</html>
""";
    }
}
