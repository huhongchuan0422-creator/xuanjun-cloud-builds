package com.xuanjun.customer.review;
public class RoutesTest {
    private static int passed;
    private static void check(boolean b){ if(!b)throw new AssertionError("case "+(passed+1)); passed++; }
    public static void main(String[] args){
        String c=Routes.CENTER, e="https://beian.miit.gov.cn/";
        check(Routes.landing(c)&&Routes.landing(Routes.HOME));
        check(!Routes.resource(c+"#my-projects?redirect=1","GET",true));
        check(!Routes.resource(Routes.HOME,"POST",true));
        for(String p:new String[]{"","#my-projects","#project=fixture","#project=fixture&view=changes"}){
            check(Routes.navigation(c+p,"GET",true,false,false)==Routes.Action.CENTER);
            check(Routes.resource(c+p,"GET",true));
        }
        for(String bad:new String[]{"https://xuanjunai.xin.evil.test/customer/center/","https://xuanjunai.xin@evil.test/","http://xuanjunai.xin/customer/center/","file:///tmp/x","javascript:alert(1)","data:text/html,test","intent://x","https://xuanjunai.xin:8080/customer/center/",c+"api/me",c+"../","https://xuanjunai.xin\\@evil.test/",c+"?token=abc",e+"?next=x",e+"#p","https://unknown.test/",c+"%2e%2e/","https://xuanjunai.xin/customer/projects/"}){
            check(Routes.navigation(bad,"GET",true,true,false)==Routes.Action.DENY);
            check(!Routes.resource(bad,"GET",true));
        }
        check(Routes.navigation(e,"GET",true,true,false)==Routes.Action.CONFIRM);
        check(Routes.navigation(e,"GET",true,false,false)==Routes.Action.DENY);
        check(Routes.navigation(e,"GET",true,true,true)==Routes.Action.DENY);
        check(Routes.navigation(c,"POST",true,true,false)==Routes.Action.DENY);
        check(Routes.navigation(c,"GET",false,true,false)==Routes.Action.DENY);
        check(!Routes.resource(e,"GET",false));
        for(String name:new String[]{"app.css","app.js","api/me","api/checklist/fixture"})
            check(Routes.resource(c+name,"GET",false));
        for(String name:new String[]{"login","register","reset","request_reset","logout","verify"})
            check(Routes.resource(c+"api/"+name,"POST",false));
        check(!Routes.resource(c+"api/../foo","GET",false));
        check(!Routes.resource(c+"api/%2E./foo","GET",false));
        String w="https://xuanjunai.xin/customer/workspace/";
        String[] destinations={"","admin","delivery","display","geo/?project=fixture"};
        String[] fragments={"desktop","admin","delivery","display","geo"};
        for(int i=0;i<5;i++){
            int one=1<<i;
            String hash=c+"#xj-"+fragments[i];
            check(Routes.entry(i,0)==null);
            check(hash.equals(Routes.entry(i,one)));
            check(!Routes.resource(w+destinations[i],"GET",true,0));
            check(!Routes.resource(hash,"GET",true,0));
            check(Routes.navigation(hash,"GET",true,false,true,one)==Routes.Action.CENTER);
            for(int j=0;j<5;j++){
                String target=w+destinations[j];
                check(Routes.resource(target,"GET",true,one)==(i==j));
                check((Routes.navigation(target,"GET",true,false,false,one)==Routes.Action.CENTER)==(i==j));
            }
        }
        check(Routes.resource(c+"#xj-geo?project=fixture","GET",true,16));
        check(Routes.resource(w+"geo/?project=fixture#overview","GET",true,16));
        check(Routes.resource(w+"geo/src/geo-v4-runtime.js","GET",false,16));
        check(Routes.resource(c+"api/geo/snapshot","POST",false,16));
        check(!Routes.resource(c+"api/geo/snapshot","POST",false,1));
        check(Routes.resource(w+"api/display","POST",false,8));
        check(!Routes.resource(w+"api/display","POST",false,4));
        check(!Routes.resource(w+"api/delivery","POST",false,8));
        check(!Routes.resource(w+"api/state","GET",false,15));
        for(String value:new String[]{"","%2F","x&tenant=y","x&project=y","?q=0","x+z","x%00","x/..","x&token=a",new String(new char[129]).replace((char)0,'x')}){
            check(!Routes.resource(w+"geo/?project="+value,"GET",true,31));
            check(!Routes.resource(c+"#xj-geo?project="+value,"GET",true,31));
        }
        for(String bad:new String[]{c+"#xj-desktop?project=a",c+"#xj-admin&a=b",w+"?token=a",w+"admin/",w+"display?other=a",w+"geo/app.js?key=x",w+"geo/../admin",w+"geo/?project=q#key=secret"}){
            check(Routes.navigation(bad,"GET",true,true,false,31)==Routes.Action.DENY);
            check(!Routes.resource(bad,"GET",false,31));
        }
        System.out.println("ROUTE_TESTS_PASS "+passed);
    }
}
