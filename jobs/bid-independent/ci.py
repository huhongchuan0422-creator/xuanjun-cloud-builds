import os,hashlib,io,zipfile,subprocess
from pathlib import Path
root=Path(os.environ["RUNNER_TEMP"])
for name,run,aid,size,digest in [["bid-0.1.0-rc5.zip","52597883557","18175359608","61194","4e80337012247071dad8c3e8ecafaa1c15493a31b5f1b2772e33a7287dd9830d"],["enterprise-windows-0.1.197-bid-x64.zip","52597906452","18176897005","4285895","8532d6ddf1dc2feab949d2e485d339dd8b613f0eecaa1c8cecbe4138699bf2e1"],["general-windows-0.1.157-bid-x64.zip","52597942897","18177536381","2696496","50b2eef95f93986bfb17c2bd251a0b1ba424aa1cf0039c1c8db11f6cab661641"],["Enterprise-0.1.157-ui-review-unsigned.apk","52597949593","18177231983","90675258","08e4858cf144a474f5c0d2024d10deb4ed4646d4fd5b5c81381700486e84a175"],["Enterprise-0.1.157-unsigned.apk","52597949593","18177231983","90648062","f2877279c138fd3275f406d47fc65c055eda4fdd0a4ed635302ab3392aba150c"],["Xuanjun-AI-0.1.82-native-candidate-unsigned.apk","52597956073","18177168569","7856056","07a1bb2a3444b9e99821cee7f2060a2a9565afc779df360a12994942176bb0e2"],["Xuanjun-AI-0.1.82-native-qa-unsigned.apk","52597956073","18177168569","7871900","d68003fb5562f74f54461c6974c09cb329499914642e8d227162cd3f69a79001"]]:
    source=root/(aid+'.zip')
    if not source.exists():
        with source.open('wb') as dest:
            subprocess.run(['gh','api','repos/'+os.environ['GITHUB_REPOSITORY']+'/actions/artifacts/'+aid+'/zip'],stdout=dest,check=True)
    with zipfile.ZipFile(source) as z:
        candidates=[x for x in z.infolist() if Path(x.filename).name==name]
        assert len(candidates)==1 and candidates[0].file_size==int(size), (name,z.namelist()[:6])
        data=z.read(candidates[0])
    assert hashlib.sha256(data).hexdigest()==digest,name
    print("VERIFIED",run,aid,name,len(data),digest,flush=True)
    if name.startswith('bid-'):
        with zipfile.ZipFile(io.BytesIO(data)) as z:
            assert all(not Path(p).is_absolute() and '..' not in Path(p).parts for p in z.namelist())
            z.extractall(root/'bid-service')
    else:
        (root/'bid-clients').mkdir(exist_ok=True)
        (root/'bid-clients'/name).write_bytes(data)
