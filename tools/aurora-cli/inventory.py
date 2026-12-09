"""Generate an auditable candidate inventory from a pinned Aurora commit."""
import argparse
import json
import re
import subprocess
from collections import Counter
from pathlib import PurePosixPath

ROOT = "Project-Aurora/Project-Aurora/"
CONTROLS = re.compile(r'<(?:\w+:)?(Button|MenuItem|CheckBox|ComboBox|Slider|TextBox|ToggleButton|RadioButton|ListBox|ListView)\b')
EVENTS = re.compile(r'\b(Click|SelectionChanged|Checked|Unchecked|ValueChanged|TextChanged|MouseDoubleClick|Executed|Command)\s*=\s*"([^"\n]+)"')
BINDINGS = re.compile(r'\b([\w.]+)\s*=\s*"\{Binding(?:\s+Path=|\s+)([\w.\[\]]+)')
def rows(path, content):
    result = []
    for category, pattern in [('control',CONTROLS),('event',EVENTS),('binding',BINDINGS)]:
        for match in pattern.finditer(content):
            result.append(dict(kind=category,path=path,line=content.count('\n',0,match.start())+1,
                               values=list(match.groups()),status='untriaged'))
    return result
def inventory(repo, ref):
    def git(*args):
        return subprocess.check_output(['git','-C',repo,*args],text=True,encoding='utf-8',errors='replace')
    sha=git('rev-parse',ref).strip()
    paths=git('ls-tree','-r','--name-only',sha).splitlines()
    files=[p for p in paths if p.startswith(ROOT)]
    items=[]
    for p in files:
        if p.endswith('.xaml'):
            items.extend(rows(p,git('show',sha+':'+p)))
        if p.endswith('LayerHandler.cs'):
            items.append(dict(kind='layer-handler',path=p,line=1,values=[PurePosixPath(p).stem],status='untriaged'))
    return dict(source=sha,scope=ROOT,files=dict(xaml=sum(p.endswith('.xaml') for p in files),
        csharp=sum(p.endswith('.cs') for p in files)),counts=dict(Counter(r['kind'] for r in items)),candidates=items)
if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('repo');p.add_argument('--ref',default='HEAD')
    a=p.parse_args()
    print(json.dumps(inventory(a.repo,a.ref),indent=2))
