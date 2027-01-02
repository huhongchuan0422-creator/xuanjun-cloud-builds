"""Local text only. No file paths, system tools, web clients or billing inputs."""
import json,sys
import runtime

def main():
    turns=json.load(sys.stdin.buffer)
    if type(turns)!=list or len(turns)%2!=1:
        raise ValueError()
    if not all(type(s)==str and s.strip() for s in turns):
        raise ValueError()
    if getattr(runtime,'CHAT_ROLES',False):
        messages=[{'role':'user' if i%2==0 else 'assistant','content':value} for i,value in enumerate(turns)]
    else:
        messages=turns[0] if len(turns)==1 else '\n'.join(
            ('用户：' if i%2==0 else '回复：')+value for i,value in enumerate(turns))
    with runtime.inference() as generate:
        answer=generate('你是玄钧AI新本机文本助手。用用户的语言回答最后的问题，遵循明确的格式要求。根据所给文字解答、写作、翻译或整理。无法直接操作电脑或访问外部信息，不能声称已执行操作。需要操作电脑时可提示用户主动打开看屏协助。不要编造价格和账户信息。',messages)
    if not answer:raise ValueError()
    sys.stdout.buffer.write(answer.encode('utf8'))

if __name__=='__main__':
    try:
        main()
    except runtime.IncompleteReply as error:
        sys.stdout.buffer.write(error.args[0].encode('utf8'))
        sys.exit(73)
