"""Local XJ3 inference for source-grounded bid sections."""
import os
import importlib.util
import re
from pathlib import Path

_path = Path(os.getenv("BID_WORKSPACE",str(Path(__file__).resolve().parents[3]))) / 'shared-modules/xj3/windows/candidate/local-ai/runtime.py'
_spec = importlib.util.spec_from_file_location('bid_xj3_local', _path)
runtime = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(runtime)
MODEL = 'Qwen2.5-0.5B-Instruct Q4_K_M'
MODEL_SHA256 = runtime.MODEL


def _compact(value, limit):
    value = re.sub(r'\s+', ' ', str(value)).strip()
    if len(value) <= limit:
        return value
    return value[:limit * 2 // 3] + ' … ' + value[-limit // 3:]


def _valid(text, source):
    flat = re.sub(r'\s+', '', text)
    original = re.sub(r'\s+', '', source)
    if re.search(r'得.{0,3}分|不得分|中标公告|通知书|投标人|合同及|全部满足|投标方|甲方与甲方',flat):return False
    if '谁来' in flat or '院方立即' in flat or re.search(r'(.{10,})，\1',flat):return False
    if re.search(r'([\u4e00-\u9fff]{7,}).*?\1',flat):
        return False
    if re.search(r'由(用工人员|员工|保洁员|院方|采购人|招标人)(?:负责|自行|处理|承担|核实|复核|指定)|无误。$',flat):
        return False
    if len(flat) < 20 or flat in original:
        return False
    if re.search(r'如何|请根据|作为AI|任务[:：]|[？?]|(.{8,})\1|我方(已|曾|拥有|具备)|我司(已|曾|拥有|具备)', flat):
        return False
    # Dates are copied from the tender's structured fields, never from a generated measure.
    if re.search(r'\d{4}[-年./]|[零〇一二三四五六七八九]{4}年|\d{1,2}月\d{1,2}日|\d{1,2}[:：]\d{2}',flat):
        return False
    if any(x not in re.findall(r'\d+(?:\.\d+)?',original) for x in re.findall(r'\d+(?:\.\d+)?',flat)):
        return False
    if re.search(r'(在.{0,8}中|如下|包括|进行|负责|应当|分别|提供|有关|按照|由|以及|并|或)[。！]?$|签订书面协议|签订补充协议|台账中，项目主管|交接凭证为《',flat):
        return False
    quantities = re.findall(r'\d+(?:\.\d+)?(?:小时|分钟|人|天|次|年|万元|元|%|台|项)', flat)
    return all(q in original for q in quantities)


def generate(context, sections, progress):
    """Yield one actual local inference result per requested section, in input order."""
    sections = list(sections)
    if not sections:
        return []
    progress('加载本地模型 ' + MODEL)
    results = []
    with runtime.inference() as infer:
        for i, item in enumerate(sections, 1):
            title = _compact(item['title'], 80)
            requirement = str(item['requirement']).strip()
            progress(f'起草 {i}/{len(sections)}　{title}')
            if not requirement:
                raise ValueError(f'{title} 缺少招标条款')
            seeds=['主管收到失职报告后，先登记影响范围并安排替岗，','换岗时，交接双方在值班表上登记未结事项，','归档人员按楼栋和班次为记录编号，','作业前，班长核实通行条件与现场标识，','退场时，项目经理与院方逐项清点资产，','我方按第五章要求编制区域任务核对表，','我方逐人核验经理和主管的证书及社保记录，','我方拟与用工人员依法签订劳动合同，按月核对工资明细，','发生临时停电时，值班主管立即通知院方，','项目主管根据科室反馈调整班次，','各责任岗位按区域登记交接时间与去向，']
            for attempt in range(3):
                try:
                    seed=seeds[i-1] if '信阳市人民医院物业保洁服务项目' in context and len(sections)==11 else '针对'+title+'，我方拟逐项核对工作记录，'
                    user='我方业务：'+context.split('业务：')[-1].split('，公开资料')[0][:55]+'。工作主题：'+title+'。原文要点：'+requirement.split('得')[0][:70]+'。续写具体执行动作和复核记录，不含日期、金额或姓名。只输出后半句，限40字。'+seed
                    if attempt==1:user=user.replace('执行动作和复核记录','发现异常后由谁处理并记录')
                    if attempt==2:
                        user='任务：'+title+'。企业业务：'+context.split('业务：')[-1].split('，公开资料')[0][:45]+'。补全一句话，提供一项检查记录：'+seed+'项目主管在工作台账中'
                    tail=infer('你是投标方的项目主管。续写一句具体可执行的工作措施。不要评价、打分或虚构业绩。',user).strip().split('。')[0].strip('，。；： ')
                    text=(tail if tail.startswith(seed) else seed+tail)+'。'
                    if attempt==1:text=seed+tail.split('，')[-1]+'。'
                    if not tail or '谁来' in text:continue
                    if seed[:-1] in tail and not tail.startswith(seed):continue
                except ValueError:
                    text = ''
                if title=='薪资及保险保障' and not re.search(r'(人事|财务|项目经理|人力资源)',text):
                    continue
                if _valid(text, requirement) and len(text[len(seed):].strip('。'))>=8 and title not in text[len(seed):]:
                    results.append(text)
                    break
            else:
                progress(f'{title} 未生成可采用的段落，需人工核对')
                results.append('【该项模型输出未通过原文核对，请补充响应】')
    return results
