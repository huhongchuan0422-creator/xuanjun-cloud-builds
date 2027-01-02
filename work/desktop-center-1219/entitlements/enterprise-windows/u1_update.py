"""U1 QA only. Keep Native.wxs major upgrades inside the MSI rollback transaction."""
import uuid
from xml.etree import ElementTree as ET

FAMILY = 'F1AD8E78-FB1B-4FE9-82AF-91F7E84511D6'
SAME = 'U1_SAME_VERSION'
CONDITION = 'Installed OR NOT ' + SAME


def configure(product, version):
    # MajorUpgrade checks strictly newer/older releases. A different ProductCode
    # for the same version must not acquire the same files and HKCU key.
    if product.get('UpgradeCode').strip('{}').upper() != FAMILY:
        raise ValueError('Wrong U1 QA upgrade family')
    major = product.find('{*}MajorUpgrade')
    if major is None or major.get('Schedule') != 'afterInstallInitialize':
        raise ValueError('Expected Native.wxs transactional upgrade')
    ns = product.tag.split('}')[0] + '}'
    related = ET.SubElement(product, ns + 'Upgrade', Id=FAMILY)
    ET.SubElement(related, ns + 'UpgradeVersion', Property=SAME, OnlyDetect='yes',
                  Minimum=version, Maximum=version, IncludeMinimum='yes', IncludeMaximum='yes')
    ET.SubElement(product, ns + 'Condition', Message='已安装同版本的玄钧AI新。').text = CONDITION
    ET.SubElement(product, ns + 'Property', Id='MSIRESTARTMANAGERCONTROL', Value='DisableShutdown')


def verify(msi, version):
    """Read the actual MSI tables, following windows/upgrade_contract.py."""
    from _msi import MSIDBOPEN_READONLY, OpenDatabase

    db = OpenDatabase(str(msi.resolve()), MSIDBOPEN_READONLY)

    def rows(table):
        view = db.OpenView('SELECT * FROM ' + table)
        try:
            view.Execute(None)
            out = []
            while record := view.Fetch():
                out.append(tuple(record.GetString(i+1) for i in range(record.GetFieldCount())))
            return out
        finally:
            view.Close()

    props = dict(rows('Property'))
    family = '{' + FAMILY + '}'
    if (props['ProductVersion'] != version or props['UpgradeCode'] != family
            or props.get('MSIRESTARTMANAGERCONTROL') != 'DisableShutdown' or 'ALLUSERS' in props):
        raise ValueError('Unexpected U1 QA update scope')
    native = next(row for row in rows('Component') if row[0] == 'Native')
    if uuid.UUID(native[1]) != uuid.uuid5(uuid.UUID(FAMILY), 'main') or native[2] != 'INSTALLFOLDER':
        raise ValueError('U1 QA component changed')
    expected = {
        (family, '', version, '', '1', '', 'WIX_UPGRADE_DETECTED'),
        (family, version, '', '', '2', '', 'WIX_DOWNGRADE_DETECTED'),
        # Detect only (2), both inclusive boundaries (256 and 512).
        (family, version, version, '', '770', '', SAME),
    }
    if set(rows('Upgrade')) != expected:
        raise ValueError('Unexpected U1 QA upgrade range')
    if not {CONDITION, 'NOT WIX_DOWNGRADE_DETECTED'} <= dict(rows('LaunchCondition')).keys():
        raise ValueError('Missing U1 QA version protection')
    order = {action: int(seq) for action, _, seq in rows('InstallExecuteSequence')}
    steps = ['FindRelatedProducts', 'LaunchConditions', 'InstallValidate', 'InstallInitialize',
             'RemoveExistingProducts', 'InstallFiles', 'InstallFinalize']
    if not all(order[a] < order[b] for a, b in zip(steps, steps[1:])):
        raise ValueError('Unsafe U1 QA upgrade order')
    return dict(sequence={k: order[k] for k in steps}, sameVersion='detectOnly',
                component=native[1], restartManager=props['MSIRESTARTMANAGERCONTROL'])
