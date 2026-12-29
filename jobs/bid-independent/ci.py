import os,hashlib,io,zipfile,subprocess
from pathlib import Path
root=Path(os.environ["RUNNER_TEMP"])
for name,run,aid,size,digest in [["bid-0.1.0-rc6.zip","52600477689","18176954095","64468","025624a6488412b54385d29ccb4c6386c8b4ef7aebd0d3fe6b34a21a61b20110"],["enterprise-windows-0.1.197-bid-x64.zip","52600484737","18178841008","4286426","012f4ce67dcda12d6cb14eabac9692d6dba5ba4e4d7099d6c001a69d34fb5acd"],["general-windows-0.1.157-bid-x64.zip","52600491590","18178572710","2697025","605ee24c16216f6b189972383f067022bbb25874d5bec9e3cc31bfad28e79d3d"],["Enterprise-0.1.157-ui-review-unsigned.apk","52600498763","18177837786","90677062","00077a3073850de7c77adc6ff3d0d3bc02e637f8fc44969ea09a53e59b669340"],["Enterprise-0.1.157-unsigned.apk","52600498763","18177837786","90649866","0f51bf8865ec648138f5f5b152fa691a9c7ec71197a7f6228328c68cd68ac140"],["Xuanjun-AI-0.1.82-native-candidate-unsigned.apk","52600505614","18177023611","7857860","71dead80096f53205305edc27554b414f3f03da7aeb9acfad8a0e6131420bbed"],["Xuanjun-AI-0.1.82-native-qa-unsigned.apk","52600505614","18177023611","7873704","e4cf0eceecd17b113afd8f51eab08b447a6758277459b55b41c5e44958815043"]]:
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
