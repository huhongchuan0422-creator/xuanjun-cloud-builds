package com.xuanjun.customer.review;

import java.net.URI;
import java.util.Locale;

final class Routes {
    static final String CENTER = "https://xuanjunai.xin/customer/center/";
    static final String HOME = CENTER+"#my-projects";
    static boolean landing(String url){return CENTER.equals(url)||HOME.equals(url);}
    static final String ROOT = "/customer/center/";
    // Release capabilities, never sourced from an Intent, web page or URL.
    // Each bit requires a deployed and verified destination. Current evidence: 5 x HTTP 404.
    static final int VERIFIED = 0;
    static final int DESKTOP=1, ADMIN=2, DELIVERY=4, DISPLAY=8, GEO=16;
    private static final String WORK="/customer/workspace/";
    private static final String[] KEYS={"desktop","admin","delivery","display","geo"};
    private static final String[] ENDPOINTS={"","admin","delivery","display","geo/"};
    static String entry(int i,int verified){
        if(i<0 || i>=KEYS.length || (verified & (1<<i))==0)return null;
        return CENTER+"#xj-"+KEYS[i];
    }
    private static boolean topPage(URI u,int verified){
        String path=u.getRawPath(), hash=u.getRawFragment(), query=u.getRawQuery();
        if (ROOT.equals(path) && query==null) {
            if(hash==null || hash.isEmpty() || hash.equals("changes") || hash.equals("my-projects") ||
                hash.matches("project=[A-Za-z0-9_-]{1,128}(&view=changes)?"))return true;
            for(int i=0;i<KEYS.length;i++) if((verified & (1<<i))!=0 &&
                hash.equals("xj-"+KEYS[i]))return true;
            return (verified&GEO)!=0 && hash.matches("xj-geo\\?project=[A-Za-z0-9_-]{1,128}");
        }
        for(int i=0;i<ENDPOINTS.length;i++) {
            if((verified & (1<<i))==0 || !path.equals(WORK+ENDPOINTS[i]))continue;
            if(i!=4)return query==null && hash==null;
            return query!=null && query.matches("project=[A-Za-z0-9_-]{1,128}") &&
                (hash==null || hash.matches("[a-zA-Z][a-zA-Z0-9_-]{0,40}"));
        }
        return false;
    }
    enum Action { CENTER, CONFIRM, DENY }

    private static URI parse(String raw) {
        if (raw == null || raw.length()>4096 || raw.indexOf('\\')>=0) return null;
        try {
            URI u = new URI(raw);
            if (!"https".equalsIgnoreCase(u.getScheme()) || u.getHost()==null ||
                !u.getHost().equalsIgnoreCase(u.getRawAuthority()) || u.getRawUserInfo()!=null ||
                u.getPort()!=-1 || u.getHost().endsWith(".")) return null;
            String path = u.getRawPath().toLowerCase(Locale.ROOT);
            if (path.contains("%2e") || path.contains("%2f") || path.contains("%5c") ||
                path.contains("%25") || path.contains("//") || !u.normalize().equals(u)) return null;
            return u;
        } catch (Exception invalid) { return null; }
    }

    private static boolean own(URI u) {
        return u != null && "xuanjunai.xin".equalsIgnoreCase(u.getHost());
    }

    static Action navigation(String raw, String method, boolean top, boolean gesture, boolean redirect) {
        return navigation(raw,method,top,gesture,redirect,VERIFIED);
    }
    static Action navigation(String raw,String method,boolean top,boolean gesture,boolean redirect,int verified){
        URI u = parse(raw);
        if (!top || !"GET".equals(method) || u == null) return Action.DENY;
        if (own(u) && topPage(u,verified)) return Action.CENTER;
        if (!gesture || redirect || u.getRawQuery()!=null || u.getRawFragment()!=null ||
            (own(u) && !"/".equals(u.getRawPath()))) return Action.DENY;
        if (!"/".equals(u.getRawPath()) ||
            !(own(u) || "beian.miit.gov.cn".equalsIgnoreCase(u.getHost()))) return Action.DENY;
        return Action.CONFIRM;
    }

    static boolean resource(String raw, String method, boolean top) {
        return resource(raw,method,top,VERIFIED);
    }
    static boolean resource(String raw,String method,boolean top,int verified){
        URI u = parse(raw);
        if (!own(u)) return false;
        String path = u.getRawPath();
        if (top) return topPage(u,verified) && "GET".equals(method);
        if (u.getRawQuery()!=null || u.getRawFragment()!=null)return false;
        if (path.startsWith(WORK)) {
            String asset=path.substring(WORK.length());
            if (asset.startsWith("api/")) {
                if(!"POST".equals(method))return false;
                if(asset.equals("api/delivery"))return (verified&DELIVERY)!=0;
                if(asset.equals("api/display"))return (verified&DISPLAY)!=0;
                if(asset.equals("api/state"))return (verified&15)!=0;
                return (verified&(DESKTOP|ADMIN))!=0 &&
                    asset.matches("api/(preferences|draft|compose|listing|price|quote|create|advance|job|custom|earn|share)");
            }
            if(!"GET".equals(method))return false;
            if(asset.equals("style.css"))return (verified&15)!=0;
            if(asset.equals("desktop.js"))return (verified&(DESKTOP|ADMIN))!=0;
            if(asset.equals("display.js"))return (verified&DISPLAY)!=0;
            if(asset.equals("delivery.js"))return (verified&DELIVERY)!=0;
            return (verified&GEO)!=0 &&
                asset.matches("geo/(app\\.js|detail-pages\\.js|ecosystem\\.css|styles\\.css|readability\\.css|src/(api|geo|geo-v4-runtime|geo-v4-http-service)\\.js)");
        }
        if(path.startsWith(ROOT+"api/geo/"))
            return (verified&GEO)!=0 && "POST".equals(method) && path.matches(ROOT+"api/geo/(snapshot|command)");
        if (path.startsWith(ROOT+"api/")) return "GET".equals(method) || "POST".equals(method);
        return "GET".equals(method) && (path.equals(ROOT+"app.js") || path.equals(ROOT+"app.css"));
    }
}
