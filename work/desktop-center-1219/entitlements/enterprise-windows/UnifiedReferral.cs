using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;

partial class Workspace {
    sealed class CompanyCredit {
        public long at,creditedFen;
        public string reference,title;
    }
    sealed class CompanyReferrals {
        public string org,member,grantRevision;
        public int total;
        public DirectRecord[] direct;
        public CompanyCredit[] commissions;
        public long? netFen;
    }

    FrameworkElement UnifiedReferralPage(EnterpriseClient.Item owner,Func<bool> current,bool details){
        var body=new StackPanel();
        var card=new Border{Child=body,Background=Ink("#ffffff"),BorderBrush=Ink("#dce8f7"),
            BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(10),
            Margin=new Thickness(4,10,4,8),Padding=new Thickness(16)};
        bool busy=false;
        Action load=null;
        load=async()=>{
            if(busy||!card.IsLoaded||!current())return;
            busy=true;
            body.Children.Clear();
            body.Children.Add(Text("正在读取…"));
            try{
                var data=await enterprise.SendWorkforce<CompanyReferrals>(new{action="enterprise_referral"});
                if(!card.IsLoaded||!current())return;
                if(data.org!=owner.org||data.member!=owner.id||data.grantRevision!=owner.grantRevision)
                    throw new UnauthorizedAccessException();
                body.Children.Clear();
                DrawCompanyReferrals(body,data,details);
                body.Children.Add(Btn("刷新记录",load));
            }catch(OperationCanceledException){}
            catch(UnauthorizedAccessException){
                if(!card.IsLoaded||!current())return;
                body.Children.Clear();
                body.Children.Add(Text("当前企业未授权查看推荐记录。"));
                HandleUnifiedDenial();
            }catch(Exception){
                if(!card.IsLoaded||!current())return;
                body.Children.Clear();
                body.Children.Add(Text("未能读取当前企业的推荐记录。"));
                body.Children.Add(Btn("重新读取",load));
            }finally{busy=false;}
        };
        card.Loaded+=(s,e)=>load();
        return card;
    }

    void DrawCompanyReferrals(StackPanel body,CompanyReferrals data,bool details){
        var rows=new List<string[]>();
        if(!details){
            body.Children.Add(Text("邀请链接",14,true));
            body.Children.Add(Text("暂无可用邀请链接。"));
            body.Children.Add(new Button{Content="复制邀请链接",IsEnabled=false,
                HorizontalAlignment=HorizontalAlignment.Left,Padding=new Thickness(12,5,12,5),Margin=new Thickness(4)});
            ReferralHeading(body,"邀请好友明细","时间为北京时间");
            foreach(var r in data.direct)
                rows.Add(new[]{r.masked,ReferralTime(r.created),"—","—","—","—"});
            ReferralTable(body,new[]{"好友","邀请绑定时间","注册时间","首次消费","消费情况","抵扣券奖励"},
                new[]{168,111,87,136,106,177},rows,"暂无邀请记录");
        }else{
            body.Children.Add(Text("时间为北京时间",12));
            ReferralHeading(body,"推荐记录","共 "+data.total+" 人"+(data.total>data.direct.Length?" · 显示 "+data.direct.Length+" 条":""));
            foreach(var r in data.direct)rows.Add(new[]{r.masked,ReferralTime(r.created),"已绑定"});
            ReferralTable(body,new[]{"好友账号","绑定时间","绑定状态"},new[]{366,287,153},rows,"暂无推荐记录");
            rows.Clear();
            ReferralHeading(body,"返佣记录","累计净返佣 "+(data.netFen.HasValue?
                "¥"+(data.netFen.Value/100m).ToString("F2",CultureInfo.InvariantCulture):"—"));
            foreach(var r in data.commissions){
                var amount=(r.creditedFen<0?"−":"+")+"¥"+Math.Abs(r.creditedFen/100m).ToString("F2",CultureInfo.InvariantCulture);
                rows.Add(new[]{ReferralTime(r.at),r.reference,LocalizedBusinessName(BusinessName(r.title)),"—",
                    amount,r.creditedFen<0?"已冲回":"已入账"});
            }
            ReferralTable(body,new[]{"入账时间","关联订单","返佣事由","贡献者","返佣变动","入账状态"},
                new[]{158,109,151,220,84,84},rows,data.netFen.HasValue?"暂无返佣记录":"未取得返佣记录");
            rows.Clear();
            ReferralHeading(body,"生态权益值记录","当前总值 —");
            ReferralTable(body,new[]{"发生时间","来源","变动","变动后权益值","关联记录"},
                new[]{234,125,113,174,161},rows,"未取得企业生态权益值明细");
        }
        body.Children.Add(Text("— 表示当前未取得该项数据。",12));
    }
}
