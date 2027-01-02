"""信财公开招标-2025-99 第六章原格式编排，公开原件加企业待核资料。"""
from pathlib import Path
import re
from docx import Document
from docx.shared import Pt,Cm,RGBColor
from docx.oxml import OxmlElement
from docx.oxml.ns import qn

def build(out,pages,company,sections,answers):
    out=Path(out)
    out.mkdir(parents=True,exist_ok=True)
    def clean(x):
        if isinstance(x,(list,tuple)): return '；'.join(map(clean,x))
        if isinstance(x,dict): return '，'.join(f'{k} {clean(v)}' for k,v in x.items())
        return re.sub(r'[\x00-\x08\x0b-\x1f]','',str(x or '')).strip()
    def source(n):
        return re.sub(r'\s+','',pages[n-1]).removeprefix(str(n))
    project='信阳市人民医院物业保洁服务项目'
    code='信财公开招标-2025-99'
    if len(pages)!=65 or project not in source(1) or code not in source(1):
        raise ValueError('本格式仅适用于信财公开招标-2025-99原件')
    name=clean(company.get('name')) or '【投标人全称】'
    scope=clean(company.get('scope'))
    cases=clean(company.get('cases'))
    titles=['一、投标函','二、授权委托书','三、投标人资格文件','四、开标一览表','五、投标人业绩汇总表','六、中小企业声明函（服务）','七、投标文件服务方案','八、其他资料及实质性优惠文件','九、反商业贿赂承诺书','十、河南省政府采购合同融资政策告知函']
    def new():
        d=Document()
        s=d.sections[0]
        s.page_width,s.page_height=Cm(21),Cm(29.7)
        s.top_margin=s.bottom_margin=Cm(2.3)
        s.left_margin=s.right_margin=Cm(2.4)
        for k,size in [('Normal',10.5),('Heading 1',17),('Heading 2',13),('Heading 3',11),('Title',22)]:
            style=d.styles[k]
            style.font.name='Arial'
            style._element.get_or_add_rPr().rFonts.set(qn('w:eastAsia'),'微软雅黑')
            style.font.size=Pt(size)
            style.font.color.rgb=RGBColor.from_string('21354A' if k=='Normal' else '184E99')
            style.paragraph_format.space_after=Pt(6)
            style.paragraph_format.line_spacing=1.28
        s.header.paragraphs[0].add_run(project+'  /  '+code).font.size=Pt(9)
        foot=s.footer.paragraphs[0]
        foot.add_run('未签署草稿    ·    企业资料、承诺与报价待核    /    ').font.size=Pt(9)
        pg=OxmlElement('w:fldSimple');pg.set(qn('w:instr'),'PAGE');foot._p.append(pg)
        return d
    def part(d,n):
        p=d.add_paragraph
        h=lambda x:d.add_heading(x,2)
        def table(head,rows):
            t=d.add_table(rows=0,cols=len(head));t.style='Table Grid'
            for idx,row in enumerate([head]+list(rows)):
                r=t.add_row();pr=r._tr.get_or_add_trPr()
                if not idx:pr.append(OxmlElement('w:tblHeader'))
                pr.append(OxmlElement('w:cantSplit'))
                for c,v in zip(r.cells,row):
                    para=c.paragraphs[0];para.paragraph_format.space_before=Pt(3);para.paragraph_format.space_after=Pt(3)
                    run=para.add_run(clean(v));run.font.size=Pt(9);run.bold=not idx
                    if not idx:
                        sh=OxmlElement('w:shd');sh.set(qn('w:fill'),'E5EFFC');c._tc.get_or_add_tcPr().append(sh)
            p()
        def sign():
            p('投标单位（盖章）　'+name+'\n法定代表人或其委托代理人（签字或盖章）　【待签】\n日期　【年　月　日】')
        d.add_heading(titles[n-1],1)
        if n==1:
            p('致：信阳市人民医院')
            p(name+'授权【委托代理人姓名及职务】为本项目委托代理人，参加贵方组织的'+project+'（采购项目编号：'+code+'）的有关活动，并对相关服务进行投标。为此承诺如下：')
            p('1. 投标服务总报价为人民币（大写）【金额大写】元，（小写）【年度含税总报价】元/年。')
            x=source(52).split('2.如我方',1)[-1].split('联系人：')[0]
            for v in re.split(r'(?=[3-6][.．]我)', '2.如我方'+x):p(v)
            p('联系人　【姓名】　　　　电话　【电话】\n传真　【传真】　　　　电子邮箱　【邮箱】\n地址　【地址】　　　　邮政编码　【邮编】')
            sign()
        if n==2:
            p('致：信阳市人民医院')
            p('本授权书声明：我【法定代表人姓名】是'+name+'法定代表人，现代表本公司授权【被授权人姓名、职务】为本公司的合法代理人，参加'+project+'投标事宜，并以本公司名义处理一切与之有关的事宜，其法律后果由我方承担。')
            p('委托期限：本授权委托书至投标有效期结束前始终有效。代理人无转委托权。')
            table(['人员','身份证正面','身份证反面'],[['法定代表人','【附正面】','【附反面】'],['委托代理人','【附正面】','【附反面】']])
            p('投标单位（公章）　'+name+'\n法定代表人（签字或盖章）　【待签】　身份证号码　【待补】\n委托代理人（签字）　【待签】　身份证号码　【待补】\n日期　【年　月　日】')
        if n==3:
            table(['审查事项','对应材料'],[
                ['主体及履约能力',name+'\n'+(scope or '【经营范围】')+'\n【营业执照、履约能力证明或对应承诺】'],
                ['财务、纳税和社保','【按前附表补证明或适用的信用承诺函】'],
                ['信用及关联关系','【信用查询、无重大违法记录及关联关系核查材料】'],
                ['中小企业资格','见第六部分。行业为物业管理，须核实划型数据。'],
                ['授权及签章','见第二部分，签字或盖章待完成。']])
            d.add_page_break()
            h('附件　信阳市政府采购供应商信用承诺函')
            p('致：信阳市人民医院\n单位名称　'+name+'\n统一社会信用代码　【待补】\n法定代表人　【姓名】\n联系地址和电话　【待补】')
            v=source(55);body=v[v.index('为维护'):v.index('供应商（印章）')]
            for s in re.split(r'(?=[一二]、我单位|（[一二三四五六七八]）)',body):
                if s:p(s)
            p('供应商（印章）　'+name+'\n法定代表人、负责人、本人或授权代表（签字或印章）　【待签】\n日期　【年　月　日】')
        if n==4:
            table(['项目','响应'],[['项目名称',project],['投标人',name],['投标报价','大写　【金额大写】元\n小写　【年度含税总报价】元/年'],['服务期','3 年，合同一年一签，经采购方年度考核合格后方可续签。'],['投标有效期','自投标截止日起 60 日历天'],['备注','年度包干价包含本项目全部费用，采购人不另行支付。']])
            sign();d.add_page_break();h('（一）人员配备及费用一览表')
            p('金额单位：元。人数依照招标文件第 32–35 页。')
            jobs=[('管理人员',2),('普通保洁',91),('医废回收',3),('生活垃圾回收',2),('地巾清洗',2),('设备机洗',3),('应急保障',4)]
            table(['序号','岗位','人数','月工资/人','年度工资','备注'],[[str(i),k,str(q),'【待核】','【待核】','12 个月'] for i,(k,q) in enumerate(jobs,1)]+[['合计','全部岗位','107','—','【待核】','']])
            table(['其他年度费用','金额（元）'],[[k,'【待核】'] for k in ['社保、保险及福利','替班、临时用工及加班','工具设备、耗材、服装及培训','清运、管理及办公','税金、其他支出及利润','年度含税总报价（含工资）']])
            sign()
        if n==5:
            table(['序号','项目名称','采购单位','合同金额（元）','签约日期','备注'],[[str(i),'【名称】','【甲方】','【金额】','【日期】','【附件号】'] for i in range(1,4)])
            if cases:p('企业提供的业绩线索（待逐份核验）　'+cases)
            p('每项附 2022 年 1 月 1 日起签订、覆盖物业服务的合同扫描件、中标通知书和中标公告网页截图。')
            sign()
        if n==6:
            p('本公司郑重声明，根据《政府采购促进中小企业发展管理办法》（财库〔2020〕46 号）的规定，本公司参加信阳市人民医院的'+project+'采购活动，服务全部由符合政策要求的中小企业承接。相关企业的具体情况如下：')
            p('1. 物业保洁服务，属于物业管理行业。承接企业为'+name+'，从业人员【人数】人，营业收入【金额】万元，资产总额【金额】万元，属于【按实填写中型、小型或微型企业】。')
            p('以上企业，不属于大企业的分支机构，不存在控股股东为大企业的情形，也不存在与大企业的负责人为同一人的情形。')
            p('本企业对上述声明内容的真实性负责。如有虚假，将依法承担相应责任。')
            p('企业名称（盖章）　'+name+'\n日期　【年　月　日】')
            p('从业人员、营业收入、资产总额填报上一年度数据。无上一年度数据的新成立企业可不填报。划型参考招标文件第 60–61 页。')
        if n==7:
            p(name+'拟承担本项目物业保洁服务，按院方需求组织现场管理、人员配备、费用核对、考核整改与资料交接。')
            h('7.1　区域、岗位和班次')
            table(['责任区','配置人数','主要协调事项'],[['医疗区 1 号楼','20','地下室、门诊、公共区域与楼层窗口'],['医疗区 2 号楼','28','门诊、体检及病区需求'],['医疗区 3 号楼','33','急诊及病区交接协调'],['行政楼及其他区域','26','管理、外围、车库、专项岗位和应急保障']])
            p('经理为院方统一联系人，主管核对各岗实名表及替班名单。普通班服务窗口为每日 06:30–11:30、14:00–17:30，应急保障日间 06:30–17:30、夜间 17:30–次日 06:30。按科室需求调整排班并安排轮休，服务窗口不作个人连续工时。')
            p('拟以 107 人为配置基准。接院方书面调整通知后，主管核对区域和班次变动，经理确认人员清单及费用调整依据，财务按确认日期更新费用台账。')
            h('7.2　逐项响应')
            for i,(s,a) in enumerate(zip(sections,answers),1):
                d.add_heading('7.2.'+str(i)+'　'+clean(s['title']),3)
                p(clean(a) or '【待补充本项响应】')
            h('7.3　接管、退场与人员失职责任')
            p('接管前会同总务科逐楼确认点位、设施、在办事项和责任边界。双方登记数量、状况、遗留问题、处置人和移交日期。首班由主管核验到岗及物品领用情况，异常点位列入首周复查清单。')
            p('发生人员失职时，主管立即安排替岗，登记影响范围并报告院方。经理配合调查、恢复服务、核实损失，按合同承担相应赔偿和违约责任。对影响院方声誉的事项，由院方统一对外沟通，未经批准不得发布。')
            p('退场前按双方确定的日期完成资产盘点、钥匙及工作证归还、权限注销和未结事项移交。双方签收纸质清单和电子目录，院方资料不得私留。未按约交接时立即增派负责人补办，接受合同约定的违约处理并依法承担损失。')
            h('7.4　工作纪律、岗位培训与检查整改')
            p('岗前核对身份、制度培训和岗位考核，未完成考核不得独立上岗。每月按投诉和扣分记录组织专题复训，用现场问答、交接记录和主管复检确认效果。严禁无故脱岗、私自替换岗位、拍摄患者信息或挪用院方物品。')
            table(['节点','负责人','交付记录'],[['班前','主管','岗位、班次、到岗、缺口、替补到位时间'],['交接','交接双方','区域状态、遗失物、报修号、待办、签字'],['当班巡查','区域责任人','按第五章分区频次逐项勾记，异常交主管'],['整改复核','主管','发现时间、责任岗位、复核结果、关闭时间'],['月度评价','经理','科室意见、扣分原因、整改状态、复训与奖惩记录']])
            p('每月月初汇总科室对上月的评价，分别核算不满意、合格、满意档次，按附件考核表复核扣分。发生一次不满意即安排经理面谈和整改，连续两次不满意按院方意见复核人员安排。季度内不满意次数超过 10 次触及院方解约条件。考核奖惩按经核实的证据和用工制度执行。')
            p('文明作业按人流变化错峰安排，提前设置通行提示，保留急救通道。高风险作业必须核实资质、许可及专岗监护。各班移交表、巡查表和投诉单按楼栋、月份、编号归档，授权查阅，交接留痕。')
            h('7.5　应急协调和专项服务界面')
            p('对台风暴雨、停水停电及火情分别建立通知清单。值班主管接报后记录时间、地点与受影响区域，通知院方相应管理部门，协调通行与替补人员。服从院方现场指挥，恢复后由主管复核区域状态并形成事件报告。')
            p('生活、餐厨、杂物及医疗废物分别设责任岗位和交接台账。医疗废物、消杀隔离及公共卫生事件按院方核准的专项制度由具备资格的专业人员负责。异常立即报告院方专业部门，登记接收单位、交接责任人、时间和结案意见。专项作业文件与责任授权由院方及专业负责人核验。')
            h('7.6　用工及服务保障承诺')
            p('拟承诺自用工之日起一个月内签订劳动合同，为拟派人员购买人身意外保险。月工资不得低于 2,100 元及当年信阳市适用最低工资标准，标准提高时同步调整。财务每月核实出勤和工资表，专人复核银行回单，异常当月跟进。安排专项周转资金，确保不拖欠工资。')
            p('拟承诺按第五章全部内容组织履约。特殊情况按采购人要求免费增派人员，临时承担约定范围之外的相关工作、提供所需特殊设施设备。重要检查或大型活动前确定保障点位及备用人员，开展到岗复核，活动后汇总结案。尊重采购人意见，配合优化岗位和人员设置。')
            sign()
        if n==8:
            table(['证明事项','待附材料'],[['质量、环境、职业健康安全管理体系','各有效证书盖章扫描件及国家认监委查询截图'],['项目经理','大专及以上学历、至少 3 年物业管理经验证明、物业岗位或资格证书'],['物业主管','至少 1 年物业管理经验证明、物业岗位或资格证书'],['社保','经理和主管各附投标人自 2025 年 1 月 1 日起为其缴纳的三个月社保证明'],['其他实质性优惠','【由企业核准内容、资源来源及兑现条件，无则填无】']])
            p('附件索引　【编号、文件名、出具机构、日期、证明对应项】')
            sign()
        if n==9:
            body=source(64).split('我公司承诺：')[-1].split('投标人（盖单位公章）')[0]
            p('我公司承诺：')
            for v in re.split('(?=[一二三]、)',body):
                if v:p(v)
            sign()
        if n==10:
            body=source(65).split('各投标人：')[-1]
            p('各投标人：');p(body.replace('贷款渠道','\n\n贷款渠道'))
    full=new()
    full.add_paragraph('\n\n'+project,'Title')
    full.add_heading('投标文件',1)
    full.add_paragraph('采购项目编号　'+code+'\n\n投标人　'+name+'（盖单位公章）\n\n法定代表人或其委托代理人　【签字】\n\n日期　【年　月　日】')
    full.add_page_break();full.add_heading('目录',1)
    for i,t in enumerate(titles,1):
        full.add_paragraph(t)
        if i==4:full.add_paragraph('　　（一）人员配备及费用一览表')
    for i in range(1,11):
        full.add_page_break();part(full,i)
        d=new();part(d,i);d.save(out/f'{i:02d}.docx')
    full.save(out/'bid.docx')
