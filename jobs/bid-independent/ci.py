import os,hashlib,io,zipfile,subprocess
from pathlib import Path
root=Path(os.environ["RUNNER_TEMP"])
for name,run,aid,size,digest in [["bid-0.1.0-rc4.zip","52595895443","18175413080","52603","5c1cf5de118cbffbec3c4a4198b323a3454362d0ebbb490d45de75821ee10509"],["enterprise-windows-0.1.197-bid-x64.zip","52595909993","18174974362","4284951","2d1a590568b1e4746951e89c065c146c055097adbc40a176dac24925cc95395d"],["general-windows-0.1.157-bid-x64.zip","52595916803","18175283340","2695530","93369fc98ea71bca3c7cc8087a12710e770bbf9f8221f5c6a0e59083c642df6a"],["Enterprise-0.1.157-ui-review-unsigned.apk","52595925224","18177296044","90672126","c0270906b3d61321de5c71c83e85e17da2ce1448407a4d588a1d6891ae51fba8"],["Enterprise-0.1.157-unsigned.apk","52595925224","18177296044","90644934","6b919e9a3735abacf6869231aa55e9c508563837e3a3e8c2a479a5ffaa314e31"],["Xuanjun-AI-0.1.82-native-candidate-unsigned.apk","52595932181","18177140528","7852976","1fbc90a5af6e9d12b9a46475668b6933053031750aafc367837301055be5f619"],["Xuanjun-AI-0.1.82-native-qa-unsigned.apk","52595932181","18177140528","7868820","caf4e54cc17c3c2154ac5e4885cdd11f3402a68fe3c85422d51db0fc5e4d6b1e"]]:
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
