"""Local text only. No file paths, system tools, web clients or billing inputs."""
import json,sys
from runtime import inference

def main():
    turns=json.loads(sys.stdin.buffer.read(24000))
    if type(turns)!=list or not 1<=len(turns)<=5 or len(turns)%2!=1:
        raise ValueError()
    if not all(type(s)==str and s.strip() for s in turns) or sum(map(len,turns))>1100:
        raise ValueError()
    prompt='\n'.join(('用户：' if i%2==0 else '回复：')+v for i,v in enumerate(turns))
    if len(turns)==1:prompt=turns[0]
    with inference() as generate:
        answer=generate('你叫玄钧AI新。请用用户的语言简洁回答最后的问题，中文不超过80字。你只能讨论和整理需求，不能执行操作。不要编造价格和账户信息。',prompt)
    if not answer:raise ValueError()
    sys.stdout.buffer.write(answer.encode('utf8'))

if __name__=='__main__':main()
