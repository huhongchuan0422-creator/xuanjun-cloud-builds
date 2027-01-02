using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

// Shared by the two native Windows chat hosts. This code only builds a proposal.
// Local execution still needs a fresh match, the current grant and the user's confirmation.
partial class Workspace {
    sealed class ScreenStep {
        public string Explanation,Action,Text;
        public int Number;
    }

    static ScreenStep ScreenFieldStep(string inventory,string instruction){
        var input=Regex.Match(instruction,@"\A请?在(搜索|查找|筛选|草稿)(?:框|条件|编辑器)?(?:中|里)?(?:输入|填写|写入)[：:\s]*([\s\S]+)\z");
        if(!input.Success){
            if(Regex.IsMatch(instruction,@"\A(?:请|帮我|在|把|将).*(?:输入|填写|写入)|\A(?:输入|填写|写入)"))
                return new ScreenStep{Explanation="请写明输入位置，如“在搜索框输入 春季”或“在草稿里写入 明天见”。"};
            return null;
        }
        var field=input.Groups[1].Value;
        var term=input.Groups[2].Value.Trim();
        bool draft=field=="草稿";
        if(!draft)term=term.TrimEnd('。','！','？');
        if(!(draft?EnterpriseWindowActions.AllowedDraftText(term):EnterpriseWindowActions.AllowedText(term)))
            return new ScreenStep{Explanation="请使用简短、非敏感的文字。"};
        var names=new Dictionary<string,string[]>{
            {"搜索",new[]{"搜索","搜索框","搜索关键词","Search","Search box","Search term"}},
            {"查找",new[]{"查找","查找文本","Find","Find text"}},
            {"筛选",new[]{"筛选","筛选条件","Filter","Filter text"}},
            {"草稿",new[]{"草稿"}}
        };
        var matches=inventory.Split('\n').Where(line=>names[field].Any(name=>
            line.EndsWith(". 输入："+name,StringComparison.OrdinalIgnoreCase))).ToArray();
        int index;
        if(matches.Length!=1||!Int32.TryParse(matches[0].Split('.')[0],out index))
            return new ScreenStep{Explanation="未找到唯一的"+field+"输入框，请打开目标位置并重新读取。"};
        return new ScreenStep{Action=matches[0]+" → "+term,Text=term,Number=index,
            Explanation=draft?"确认后只填写空白草稿。":"确认后填入"+field+"词，结果请在原窗口核对。"};
    }

    // Only an explicit instruction naming a unique, observed navigation control may
    // show the confirmation button. A model-supplied number cannot select a target.
    static string RequestedControl(string instruction){
        if(String.IsNullOrWhiteSpace(instruction)||instruction.Length>400||instruction.Any(Char.IsControl))return null;
        var request=instruction.Trim().TrimEnd('。','！','!','.').TrimEnd();
        var match=Regex.Match(request,
            @"\A(?:请\s*)?(?:帮我\s*)?(?:点击|点一下|点按|选择|点开|打开|点)\s*(?<name>.+?)(?:\s*(?:按钮|选项卡|页签))?\z",
            RegexOptions.CultureInvariant);
        if(!match.Success)match=Regex.Match(request,
            @"\A(?:please +)?(?:click|select|open) +(?:the +)?(?<name>.+?)(?: +(?:button|tab))?\z",
            RegexOptions.CultureInvariant|RegexOptions.IgnoreCase);
        if(!match.Success)match=Regex.Match(request,@"\A(?:请)?(?<name>向上滚动|向下滚动|上一页|下一页)\z");
        if(!match.Success)return null;
        var label=match.Groups["name"].Value.Trim();
        if(label.Length>2&&((label.StartsWith("“")&&label.EndsWith("”"))||
            (label.StartsWith("「")&&label.EndsWith("」"))||(label.StartsWith("\"")&&label.EndsWith("\""))))
            label=label.Substring(1,label.Length-2).Trim();
        return EnterpriseWindowActions.IsNavigationLabel(label)?label:null;
    }
    static ScreenStep ScreenNavigationStep(string inventory,string instruction){
        var requested=RequestedControl(instruction);
        if(requested==null)return null;
        var entries=(inventory??"").Split('\n').Select(row=>Regex.Match(row.TrimEnd('\r'),
            @"\A([1-9][0-9]?)\. (按钮|输入)：(.+)\z")).Where(m=>m.Success).ToArray();
        var targets=entries.Where(m=>m.Groups[2].Value=="按钮"&&
            String.Equals(m.Groups[3].Value,requested,StringComparison.OrdinalIgnoreCase)).ToArray();
        if(targets.Length!=1||entries.Count(m=>m.Groups[1].Value==targets[0].Groups[1].Value)!=1)
            return new ScreenStep{Explanation="未找到唯一对应的控件，请重新读取当前画面。"};
        var target=targets[0];
        return new ScreenStep{Number=Int32.Parse(target.Groups[1].Value),Action=target.Value,
            Explanation="确认后操作「"+target.Groups[3].Value+"」。"};
    }
    static ScreenStep ParseScreenStep(string reply,string inventory,string instruction,bool control){
        var text=(reply??"").Trim();
        var step=new ScreenStep{Explanation=text};
        if(!control)return step;
        var target=ScreenNavigationStep(inventory,instruction);
        if(!text.StartsWith("#",StringComparison.Ordinal)){
            if(target!=null&&String.Equals(RequestedControl(text),RequestedControl(instruction),
                                     StringComparison.OrdinalIgnoreCase))return target;
            return step;
        }
        var lines=text.Split('\n');
        if(target==null||target.Number==0||lines[0].Trim()!="#"+target.Number||
            lines.Skip(1).Any(line=>line.TrimStart().StartsWith("#",StringComparison.Ordinal)))
            return new ScreenStep{Explanation="建议与当前指令或画面不符，没有可确认的操作。"};
        return target;
    }
}
