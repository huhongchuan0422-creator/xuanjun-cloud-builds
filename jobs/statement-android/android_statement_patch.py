"""Attach the authoritative wallet statement to the approved Android wallet view."""


def project(activity: str, pages: str) -> tuple[str,str]:
    def patch(source, before, after):
        newline = '\r\n' if '\r\n' in source else '\n'
        before,after=(part.replace('\n',newline) for part in (before,after))
        if source.count(before)!=1:
            raise ValueError('Unexpected 603058b0 Android wallet preimage')
        return source.replace(before,after)

    activity=patch(activity,'''            owner.wallet=new WalletViewData();servicePackData=null;
            pages.open(id);
            request(scope->{
                JSONObject response=http(scope,"benefits",null);
                if(account==null||!account.equals(response.opt("user_id")))throw new SecurityException();
                return response;
            },result->{
                if(display!=owner||!pages.active(id))return;
                JSONObject data=result.optJSONObject("benefits");
                if(data==null){ui.text(feedback,"暂时无法读取权益。");return;}
                presentBenefits(data,owner);
                pages.open(id);
            });''','''            final WalletViewData wallet=new WalletViewData();
            owner.wallet=wallet;servicePackData=null;
            pages.open(id);
            final String[][][] movements={null};
            request(scope->{
                JSONObject response=http(scope,"benefits",null);
                if(scope.member==null||!scope.member.equals(response.opt("user_id")))throw new SecurityException();
                JSONObject benefits=response.optJSONObject("benefits");
                if("wallet".equals(id)&&benefits!=null){
                    try{
                        movements[0]=WalletStatement.read(scope.member,benefits,cursor->
                            http(scope,"wallet_order",new JSONObject().put("op","statement_page").put("cursor",cursor)));
                    }catch(AccessDenied denied){
                        if(!scope.current()||sessionRejected(scope,denied))throw denied;
                    }catch(SecurityException wrongIdentity){
                        throw wrongIdentity;
                    }catch(Exception missingStatement){
                        if(!scope.current())throw missingStatement;
                    }
                }
                return response;
            },result->{
                if(display!=owner||owner.wallet!=wallet||!pages.active(id))return;
                JSONObject data=result.optJSONObject("benefits");
                if(data==null){ui.text(feedback,"暂时无法读取权益。");return;}
                presentBenefits(data,owner);
                if(movements[0]!=null)wallet.movements=movements[0];
                pages.open(id);
                if("wallet".equals(id)&&movements[0]==null)ui.text(feedback,"暂时无法读取钱包流水，请稍后重试。");
            });''')
    pages=patch(pages,'"关联单号",row[5],"币种","人民币"', '"关联单号",WalletStatement.label(row),"币种","人民币"')
    pages=patch(pages,'left.addView(movementLabel(row[5]),lp(-1,dp(24),0));',
                'left.addView(movementLabel(WalletStatement.label(row)),lp(-1,dp(24),0));')
    pages=patch(pages,'tap(line,row[4]+" "+row[5],()->{movement=row.clone();',
                'tap(line,row[4]+" "+WalletStatement.label(row),()->{movement=row.clone();')
    return activity,pages

