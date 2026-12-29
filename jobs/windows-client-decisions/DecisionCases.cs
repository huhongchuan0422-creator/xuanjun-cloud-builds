using System;
using System.Linq;
using System.Collections.Generic;
// Extracted decision methods only. This assembly has no UIA, media, assistant service or native inputs.
sealed class EnterpriseWindowActions
{
    static readonly HashSet<string> SafeButtons = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
        "查看", "查看详情", "预览", "下一页", "上一页", "展开", "收起", "放大", "缩小",
        "View", "View details", "Preview", "Next page", "Previous page", "Expand", "Collapse", "Zoom in", "Zoom out",
        "查看结果", "打开预览", "显示详情", "返回上一页", "前往下一页", "目录", "大纲", "概览",
        "View results", "Open preview", "Show details", "Go back", "Go forward", "Contents", "Outline", "Overview"
    };
    static readonly HashSet<string> SafeText = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
        "搜索", "搜索框", "查找", "查找文本", "筛选", "筛选条件", "搜索关键词",
        "Search", "Search box", "Search term", "Find", "Find text", "Filter", "Filter text"
    };
    static readonly HashSet<string> DraftText = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
        "草稿", "编辑草稿", "草稿正文", "草稿编辑器", "Draft", "Edit draft", "Draft text", "Draft editor"
    };
    static readonly HashSet<string> SafeTabs = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
        "主页", "概览", "目录", "大纲", "详情", "预览", "结果", "搜索结果",
        "Home", "Overview", "Contents", "Outline", "Details", "Preview", "Results", "Search results"
    };
    internal static bool IsNavigationLabel(string label)
    {
        return SafeButtons.Contains(label) || SafeTabs.Contains(label) ||
            label == "向上滚动" || label == "向下滚动";
    }
    static readonly string[] Sensitive = {
        "密码", "验证码", "密钥", "账号", "身份证", "资金", "支付", "付款", "充值", "转账", "订单",
        "购买", "提交", "发送", "删除", "上传", "登录", "口令", "授权", "银行", "账单", "钱包",
        "password", "secret", "credential", "token", "verification", "payment", "pay ", "purchase",
        "bank", "wallet", "invoice", "transfer", "checkout", "submit", "send", "delete", "upload",
        "sign in", "log in", "account", "order", "passphrase", "passcode", "credit card",
        "出生日期", "社会保障", "收款", "退款", "银行卡", "证件", "转发", "发布", "发送给", "联系人"
    };
    internal static bool AllowedText(string text)
    {
        if (String.IsNullOrWhiteSpace(text) || text.Length > 80 || SensitiveName(text)) return false;
        if (text.Count(Char.IsDigit) > 5) return false;
        return text.All(c => Char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '_' || c == '.');
    }

    internal static bool AllowedDraftText(string text)
    {
        if (String.IsNullOrWhiteSpace(text) || text.Length > 240 || SensitiveName(text)
            || text.Count(Char.IsDigit) > 5) return false;
        const string punctuation = " .,_-!?:;，。！？：；、（）()《》\n";
        return text.All(c => Char.IsLetterOrDigit(c) || punctuation.IndexOf(c) >= 0);
    }
    static bool SensitiveName(string name)
    {
        return !String.IsNullOrEmpty(name) && Sensitive.Any(word => name.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0);
    }
}
partial class Workspace {
    static string ScreenCommandText(string raw){
        if(String.IsNullOrWhiteSpace(raw)||raw.Length>400||raw.Any(Char.IsControl))return raw;
        var match=System.Text.RegularExpressions.Regex.Match(raw.Trim(),
            @"\A(?:(?:麻烦|请)您?\s*)?(?:帮我\s*)?(?:点击一下|点击|点一下|点按|点开|打开|选择|点)\s*(?:那个|这个)?\s*(?<name>[^，,。！？?!；;、]+?)\s*(?:(?:这个|那个)?(?:按钮|选项卡|页签))?[。！!]?\z");
        if(!match.Success)return raw;
        string label=match.Groups["name"].Value.Trim();
        if(label.Length>2&&((label.StartsWith("“")&&label.EndsWith("”"))||
            (label.StartsWith("「")&&label.EndsWith("」"))||(label.StartsWith("【")&&label.EndsWith("】"))||
            (label.StartsWith("\"")&&label.EndsWith("\""))))label=label.Substring(1,label.Length-2).Trim();
        return EnterpriseWindowActions.IsNavigationLabel(label)?"点击"+label:raw;
    }
    static bool MatchingScreenStep(ScreenStep step,string original,string inventory){
        if(step==null||step.Number<1||step.Number>24||String.IsNullOrWhiteSpace(original)||String.IsNullOrEmpty(inventory))
            return false;
        var check=ScreenFieldStep(inventory,original)??ScreenNavigationStep(inventory,ScreenCommandText(original));
        if(check==null||check.Number!=step.Number||check.Action!=step.Action||check.Text!=step.Text)return false;
        string key=step.Number.ToString(System.Globalization.CultureInfo.InvariantCulture)+". ";
        var rows=inventory.Split('\n').Where(x=>x.StartsWith(key,StringComparison.Ordinal)).ToArray();
        return rows.Length==1&&step.Action==rows[0].TrimEnd('\r')+(step.Text==null?"":" → "+step.Text);
    }
    static string ScreenStopRequest(string raw){
        if(String.IsNullOrWhiteSpace(raw)||raw.Length>48||raw.Any(Char.IsControl))return null;
        var value=raw.Trim().TrimEnd('。','！','!','.').Trim();
        var action=System.Text.RegularExpressions.Regex.Match(value,
            @"\A(?:请|麻烦)?(?:立即|马上)?(停止|暂停|停一下|停下)(?:协助|看屏|操作|控制)?\z");
        if(action.Success)return action.Groups[1].Value=="暂停"||action.Groups[1].Value=="停一下"?"暂停协助":"停止协助";
        if(value.Equals("stop",StringComparison.OrdinalIgnoreCase))return "停止协助";
        if(value.Equals("pause",StringComparison.OrdinalIgnoreCase))return "暂停协助";
        return null;
    }

    sealed class SpeechScope {
        readonly object room;
        readonly string source;
        readonly long revision;
        public SpeechScope(object owner,string member,long generation){
            room=owner;source=member;revision=generation;
        }
        public bool Matches(object owner,string member,long generation){
            return owner!=null&&ReferenceEquals(room,owner)&&!String.IsNullOrWhiteSpace(member)&&
                String.Equals(source,member,StringComparison.Ordinal)&&generation==revision;
        }
    }

    static int count;
    static void Need(bool ok, string key){
        if(!ok)throw new InvalidOperationException(key);
        count++;
    }
    static ScreenStep Resolve(string inventory,string command){
        return ScreenFieldStep(inventory,command)??ScreenNavigationStep(inventory,ScreenCommandText(command));
    }
    public static void CheckAdditionalCases(){
        string entries="已读取所选窗口。\n1. 按钮：查看详情\n2. 按钮：下一页\n3. 输入：搜索\n4. 输入：草稿";
        foreach(var request in new[]{"请点击查看详情按钮","请帮我点击一下【查看详情】这个按钮。","麻烦您点一下这个「查看详情」按钮！","打开“查看详情”","Please click the View details button"}){
            var input=request.StartsWith("Please")?entries.Replace("查看详情","View details"):entries;
            var found=Resolve(input,request);
            Need(found!=null&&found.Number==1&&MatchingScreenStep(found,request,input),"unambiguous");
            Need(!MatchingScreenStep(found,request,input.Replace("1. 按钮","5. 按钮")),"changed number");
            Need(!MatchingScreenStep(found,request,input.Replace("1. 按钮","1. 输入")),"changed operation");
            Need(!MatchingScreenStep(found,request,input+"\n1. 按钮：预览"),"duplicate number");
            Need(!MatchingScreenStep(found,"下一页",input),"different prompt");
            Need(!MatchingScreenStep(found,request,input.Replace("1. 按钮：","1. 按钮：另一个")),"changed name");
        }
        foreach(var instruction in new[]{"请不要点击查看详情按钮","请勿点击下一页","请点击查看详情按钮吗？","仅解释查看详情","点击付款","点查看详情并发送","请停止操作","暂停","点击查看详情\n点击下一页","点击下一页，然后提交","请点击查看详情或者下一页","输入验证码"}){
            var candidate=Resolve(entries,instruction);
            Need(candidate==null||candidate.Number==0,"non-actionable");
        }
        var ambiguous=entries+"\n5. 按钮：查看详情";
        Need(!MatchingScreenStep(Resolve(ambiguous,"点击查看详情"),"点击查看详情",ambiguous),"duplicate label");
        string search="请在搜索框输入 春季";
        var step=Resolve(entries,search);
        Need(MatchingScreenStep(step,search,entries),"search");
        Need(!MatchingScreenStep(step,"请在搜索框输入 冬季",entries),"changed query");
        Need(!MatchingScreenStep(step,search,entries+"\n3. 按钮：查看"),"duplicate input number");
        Need(!MatchingScreenStep(Resolve(entries,"在草稿中输入密码"),"在草稿中输入密码",entries),"sensitive draft");
        Need(ScreenStopRequest("马上停止协助！")=="停止协助","stop");
        Need(ScreenStopRequest("请暂停操作")=="暂停协助","pause");
        Need(ScreenStopRequest("停一下")=="暂停协助","pause natural");
        Need(ScreenStopRequest("在草稿输入停止") == null,"do not consume text");
        Need(ScreenStopRequest("不要停止协助")==null,"do not invert");
        Console.WriteLine("COMMAND_CHECKS "+count);
        int commands=count;
        var room=new object();
        var scope=new SpeechScope(room,"member",3);
        Need(scope.Matches(room,"member",3),"current");
        Need(!scope.Matches(new object(),"member",3),"different room");
        Need(!scope.Matches(room,"member",4),"changed epoch");
        Need(!scope.Matches(room,"other",3),"different speaker");
        Need(!scope.Matches(room,"MEMBER",3),"case");
        Need(!scope.Matches(null,"member",3),"ended");
        Need(!scope.Matches(room,"",3),"unknown");
        Console.WriteLine("CALLBACK_CHECKS "+(count-commands));
    }
}
static class IsolatedDecisions {
    [STAThread] static void Main(){Workspace.CheckAdditionalCases();}
}
