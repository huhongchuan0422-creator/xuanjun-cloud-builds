using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

partial class Workspace {
    static string PeerStateLabel(string state){
        switch(state){
        case "connected":return "通话中";
        case "failed":return "连接失败";
        case "disconnected":
        case "closed":return "已断开";
        default:return "连接中";
        }
    }

}
