"""Resident offline enterprise OCR adapter, reusing the pinned Xuanjun OCR core."""
from __future__ import annotations
from services.ocr_engine import ocr_core as core
import threading,re,unicodedata
from io import BytesIO
from PIL import Image

def license_fields(lines):
    """Ordering-independent suggestions. Never decide between different identifiers."""
    output=core.extract_fields(lines,'business_license')
    fields=output['fields']
    codes,names={},{}
    for line in lines:
        text=re.sub(r'\s+','',unicodedata.normalize('NFKC',line['text']))
        confidence=min(1,max(0,float(line['confidence'])))
        for hit in core.LICENSE_RE.finditer(text.upper()):
            codes[hit.group()]=max(codes.get(hit.group(),0),confidence)
        name=re.sub(r'^(?:企业名称|名称|个体工商户名称)[:：]?','',text)
        if (re.fullmatch(r'[\u3400-\u9fffA-Za-z0-9（）()·]{3,100}(?:公司|合作社|事务所|中心|商行|工厂)',name)
                and not name.startswith(('住所','地址','经营范围','登记机关','法定代表人','发证机关'))):
            names[name]=max(names.get(name,0),confidence)
    for key,values in [('credit_code',codes),('company_name',names)]:
        if key=='credit_code' or values:
            fields.pop(key,None)
        if len(values)==1:
            value,score=next(iter(values.items()))
            fields[key]=dict(value=value,confidence=round(score,4),requires_review=score<.8,source='ocr')
    return output

class LocalReader:
    def __init__(self):
        from rapidocr import RapidOCR
        models=core._verified_model_paths()
        self._engine=RapidOCR(params={k.title()+'.model_path':v for k,v in models.items()})
        self._lock=threading.Lock()

    def read(self,data):
        import cv2,numpy as np
        if not isinstance(data,bytes) or not 0<len(data)<=8*1024*1024:raise ValueError('INVALID_IMAGE_SIZE')
        with Image.open(BytesIO(data), formats=('JPEG','PNG')) as image:
            if image.width*image.height>20000000:raise ValueError('IMAGE_PIXEL_LIMIT')
        image=cv2.imdecode(np.frombuffer(data,dtype=np.uint8),cv2.IMREAD_COLOR)
        if image is None:raise ValueError('IMAGE_DECODE_FAILED')
        with self._lock:
            raw=self._engine(image)
            lines=core.normalize_lines(raw)
        output=license_fields(lines)
        return output,lines

