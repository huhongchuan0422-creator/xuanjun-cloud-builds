"""Native MSI inspection without invoking Windows Installer actions."""
from pathlib import Path
import re
from msilib import OpenDatabase,MSIDBOPEN_READONLY

FAMILY='{1B3F76EA-4473-4ADF-A30D-6E1A2DA2DDD6}'
STEM="Xuanjun-Native-"
def require(ok,code):
    if not ok:raise ValueError(code)

def inspect(msi):
    msi=Path(msi)
    require(msi.is_file() and not msi.is_symlink(),"FILE")
    db=OpenDatabase(str(msi.resolve()),MSIDBOPEN_READONLY)
    def rows(name):
        v=db.OpenView("SELECT * FROM "+name)
        v.Execute(None)
        result=[]
        try:
            while row:=v.Fetch():
                result.append(tuple(row.GetString(i+1) for i in range(row.GetFieldCount())))
        finally:
            v.Close()
        return result
    return validate(msi.name,rows)

def validate(name,rows):
    tabs={row[0] for row in rows('_Tables')}
    require(not tabs.intersection({'CustomAction','MoveFiles','DuplicateFile','RemoveRegistry','ServiceInstall','ServiceControl','Environment','IniFile','RemoveIniFile'}),'EXTERNAL_ACTION')
    prop=dict(rows('Property'))
    version=prop['ProductVersion']
    require(re.fullmatch(r'(?:0|[1-9][0-9]{0,4})(?:\.(?:0|[1-9][0-9]{0,4})){2}',version) and
            all(n<=limit for n,limit in zip(map(int,version.split('.')),(255,255,65535))),'VERSION')
    require(name==STEM+version+'-x64.msi','FILE_NAME')
    require(prop['UpgradeCode']==FAMILY and prop['Manufacturer']=='Xuanjun' and 'ALLUSERS' not in prop and
            prop['ProductName']=='玄钧AI新 · 原生工作台预览','PRODUCT')
    require({(r[0],r[1],r[2],r[4],r[6]) for r in rows('Upgrade')}==
            {(FAMILY,'',version,'1','WIX_UPGRADE_DETECTED'),(FAMILY,version,'','2','WIX_DOWNGRADE_DETECTED')},'UPGRADE')
    require(any(r[0]=='NOT WIX_DOWNGRADE_DETECTED' for r in rows('LaunchCondition')),'DOWNGRADE')
    seq={k:int(n) for k,condition,n in rows('InstallExecuteSequence')}
    steps=['InstallValidate','InstallInitialize','RemoveExistingProducts','InstallFiles','InstallFinalize']
    require(all(seq[a]<seq[b] for a,b in zip(steps,steps[1:])),'UPGRADE_ORDER')
    dirs={name:(parent,leaf.split('|')[-1]) for name,parent,leaf in rows('Directory')}
    require(dirs['INSTALLFOLDER']==('LocalAppDataFolder','XuanjunNativePreview'),'DATA_ROOT')
    require(dirs['LocalAppDataFolder']==('TARGETDIR','.') and dirs['TARGETDIR']==('','SourceDir'),'USER_ROOT')
    allowed={'INSTALLFOLDER'}
    for _ in dirs:
        for name,(parent,leaf) in dirs.items():
            if parent in allowed:
                require(re.fullmatch(r'[a-zA-Z0-9_-]+',leaf),'FOLDER')
                allowed.add(name)
    components={r[0]:r for r in rows('Component')}
    require(all(r[2] in allowed for r in components.values()),'COMPONENT_SCOPE')
    require(all(r[2]=='' and r[3] in allowed and r[4]=='2' for r in rows('RemoveFile')),'DELETE_SCOPE')
    require(all(r[1]=='1' and r[2]==r'Software\Xuanjun\NativePreview' for r in rows('Registry')),'REGISTRY_SCOPE')
    require(all(r[3].startswith('#') and not r[5] for r in rows('Media')),'EXTERNAL_MEDIA')
    require(all(r[2].split('|')[-1] not in ('','.','..') for r in rows('File')),'FILE_NAME')
    require(all(r[1] in components and not re.search(r'[/:\\]',r[2]) for r in rows('File')),'FILE_SCOPE')
    require(all(r[1] in {'DesktopFolder','ProgramMenuFolder'} and r[4]=='[#NativeExe]' and not r[5] for r in rows('Shortcut')),'LINK_SCOPE')
    return dict(version=version,product=prop['ProductCode'],family=FAMILY,
                components={k:r[1] for k,r in components.items()},sequence=[seq[k] for k in steps])

def compare(old,new):
    require(old["family"]==new["family"]==FAMILY and old['product']!=new['product'],'FAMILY')
    require(tuple(map(int,old['version'].split('.')))<tuple(map(int,new['version'].split('.'))),'DOWNGRADE')
    shared=old['components'].keys() & new['components'].keys()
    require('Native' in shared and all(old['components'][k]==new['components'][k] for k in shared),'COMPONENT_GUID')
    return dict(previous=old['version'],current=new['version'],retainedComponents=len(shared),sequence=new['sequence'])

if __name__=='__main__':
    import sys
    a,b=map(inspect,sys.argv[1:3])
    print(compare(a,b))
    try:compare(b,a)
    except ValueError as e:require(str(e)=='DOWNGRADE','NEGATIVE')
    else:raise RuntimeError('DOWNGRADE')
    print('Reverse version rejected')
