import os,hashlib,io,zipfile,subprocess
from pathlib import Path
root=Path(os.environ["RUNNER_TEMP"])
for name,run,aid,size,digest in [["bid-0.1.0-rc2.zip","52591389091","18172959003","49438","5180520c30218be908090c7511aa39eb2fae8b63641384aea7006eb402a7900a"],["enterprise-windows-0.1.197-bid-x64.zip","52591550017","18175195625","4284112","b767e7eeed9fba75bd90d95e8e08d5f25b1cb9a9fdd19b16cbe22f2a7b78ebe7"],["general-windows-0.1.157-bid-x64.zip","52592110985","18174107591","2694689","4926499e705e58dbe45cd4c41001f2cb6d196bb4e2e3df332c62b566c8fee253"],["Enterprise-0.1.157-ui-review-unsigned.apk","52591382429","18174622835","90669170","2e3529e3980d87a6ec5f2e4bc47a49c199a61b23a19609e7859c5ee72b3afadb"],["Enterprise-0.1.157-unsigned.apk","52591382429","18174622835","90641978","0820ad41991734841cda6d3bacb8d996dba5bbe1514188b7433a902b36c59194"],["Xuanjun-AI-0.1.82-native-candidate-unsigned.apk","52591371329","18174422160","7850020","4759b84c662af07b3f4e60de308a59bb03a8ab28f461e2d3230d866a82707d9c"],["Xuanjun-AI-0.1.82-native-qa-unsigned.apk","52591371329","18174422160","7865864","d0d0d823bd3a5fae79c46a502fa62390b0fb072de06f89dcfaf0470acf1effd4"]]:
    source=root/(aid+'.zip')
    if not source.exists():
        with source.open('wb') as dest:
            subprocess.run(['gh','api','repos/'+os.environ['GITHUB_REPOSITORY']+'/actions/artifacts/'+aid+'/zip'],stdout=dest,check=True)
    with zipfile.ZipFile(source) as z:
        candidates=[x for x in z.infolist() if Path(x.filename).name==name]
        assert len(candidates)==1 and candidates[0].file_size==int(size), (name,z.namelist()[:6])
        data=z.read(candidates[0])
    assert hashlib.sha256(data).hexdigest()==digest,name
    print("RC2_VERIFIED",run,aid,name,len(data),digest,flush=True)
    if name.startswith('bid-'):
        with zipfile.ZipFile(io.BytesIO(data)) as z:
            assert all(not Path(p).is_absolute() and '..' not in Path(p).parts for p in z.namelist())
            z.extractall(root/'bid-service')
    else:
        (root/'bid-clients').mkdir(exist_ok=True)
        (root/'bid-clients'/name).write_bytes(data)
