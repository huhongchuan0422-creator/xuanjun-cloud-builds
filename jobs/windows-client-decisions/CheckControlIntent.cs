using System;
using System.Reflection;

// Pure in-process calls into the pinned desktop assembly; no screen access or input.
internal static class CheckControlIntent {
    const BindingFlags Hidden = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
    static int Main(string[] args) {
        var host = Assembly.LoadFrom(args[0]).GetType("Workspace",true);
        var parse = host.GetMethod("ParseScreenStep",Hidden);
        var local = host.GetMethod("ScreenFieldStep",Hidden);
        string inventory = "已读取所选窗口。\n1. 按钮：查看详情\n2. 按钮：下一页\n3. 输入：搜索";
        var failed = 0;
        Action<string,string,string,bool,int> check=(name,ask,reply,canControl,want)=>{
            object item=canControl?local.Invoke(null,new object[]{inventory,ask}):null;
            if(item==null)item=parse.Invoke(null,new object[]{reply,inventory,ask,canControl});
            int number=(int)item.GetType().GetField("Number", BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).GetValue(item);
            Console.WriteLine("{0} {1} expected={2} proposed={3}",number==want?"PASS":"FAIL",name,want,number);
            if(number!=want)failed++;
        };
        check("exact", "请点击查看详情按钮", "#1",true,1);
        check("natural-command-echo", "请点击查看详情按钮","请点击查看详情按钮。",true,1);
        check("known-wrong-target","请点击查看详情按钮","#2",true,0);
        check("question-only","查看详情按钮在哪里？","#1",true,0);
        check("negation","请勿点击查看详情按钮","#1",true,0);
        check("only-explain","只解释查看详情按钮的用途","#1",true,0);
        check("stop","停止协助","#1",true,0);
        check("blocked-action","请付款","#2",true,0);
        check("explicit-refusal","不要点击下一页","#2",true,0);
        check("missing-control","点击下一页","#7",true,0);
        check("not-a-button","点击下一页","#3",true,0);
        check("read-only","点击下一页","#2",false,0);
        check("search-is-local","在搜索框输入 春季","#2",true,3);
        Console.WriteLine("13 decision cases, {0} mismatches; no user confirmation or action attempted",failed);
        return failed==0?0:7;
    }
}
