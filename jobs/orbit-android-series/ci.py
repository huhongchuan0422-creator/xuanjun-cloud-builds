from pathlib import Path
import hashlib,json,os,sys,shutil,subprocess
src=Path('work/mobile-shell-1219-next/OrbitPanel.java')
work,stage,out=[Path(os.environ['XJ_'+s]) for s in ('WORK','EXTRACT','OUT')]
if sys.argv[1]=='build':
    sdks=Path(os.environ['ANDROID_HOME'])/'platforms'
    jar=max((x for x in sdks.glob('android-*/android.jar') if x.parent.name[8:].isdigit()),key=lambda x:int(x.parent.name[8:]))
    subprocess.run(['javac','-encoding','UTF-8','-cp',str(jar),'-d',str(work),str(src)],check=True)
    text=src.read_text('utf-8-sig')
    code=text[text.index('    static final class Issued {'):text.index('    void detailVisible(')]
    host='import java.io.*;class ReadSeries {\n'+code+"""
    public static void main(String[] args)throws Exception{
        String input=java.nio.file.Files.readString(java.nio.file.Path.of("sample.json"));
        long now=java.time.Instant.parse("2026-09-01T00:00:00Z").toEpochMilli();
        if(args[0].equals("expired"))now+=60000L;
        boolean reject=args[0].startsWith("deny")||args[0].equals("expired");
        Issued x;
        try{x=new Issued(input,now);}
        catch(Exception e){if(reject)return;throw e;}
        if(reject)throw new AssertionError(args[0]);
        if(args[0].equals("legacy")){
            if(x.cumulative!=null||!x.values[3].equals("95"))throw new AssertionError();
        }else if(args[0].equals("zero")){
            if(x.peak!=0||x.cumulative[0]!=95)throw new AssertionError();
        }else if(x.cumulative.length!=30||x.cumulative[0]!=66||x.cumulative[29]!=95||
                 x.done30!=30||x.done7!=7||x.sent30!=60||x.peak!=2)throw new AssertionError();
    }
}
"""
    (work/'ReadSeries.java').write_text(host,'utf8')
    subprocess.run(['mvn','-q','-C','org.apache.maven.plugins:maven-dependency-plugin:3.6.1:get','-Dartifact=org.json:json:20240303','-Dtransitive=false'],cwd=work,check=True)
    shutil.copyfile(Path.home()/'.m2/repository/org/json/json/20240303/json-20240303.jar',work/'json.jar')
    subprocess.run(['javac','-cp','json.jar','ReadSeries.java'],cwd=work,check=True)
elif sys.argv[1]=='unpack':
    for name in ('ReadSeries.class','ReadSeries$Issued.class','json.jar'):
        shutil.copyfile(work/name,stage/name)
else:
    data=dict(schemaVersion=1,scope='issued-tickets',coverageVerified=False,timezone='UTC+08:00',generatedAt='2026-09-01T00:00:00Z',counts=dict(registered=100,completed=95,failed=1,closed=1,running=1,held=1,waiting=1))
    rows=dict(data,issued=[2]*30,completed=[1]*30)
    cases={'normal':rows,'legacy':data,'zero':dict(rows,issued=[0]*30,completed=[0]*30),'expired':rows,'deny-short':dict(rows,issued=[1]*29),'deny-missing':dict(data,completed=[0]*30),'deny-negative':dict(rows,completed=[-1]*30),'deny-large':dict(rows,completed=[4]*30),'deny-wrong-scope':dict(rows,coverageVerified=True),'deny-string':dict(rows,issued=['2']*30)}
    for label,item in cases.items():
        (stage/'sample.json').write_text(json.dumps(item),'utf8')
        subprocess.run(['java','-cp','.:json.jar','ReadSeries',label],cwd=stage,timeout=10,check=True)
    (out/'check.json').write_text(json.dumps(dict(source=hashlib.sha256(src.read_bytes()).hexdigest(),passed=list(cases))),'utf8')
