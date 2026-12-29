# 죽은 코드 후보 찾기(선언만 있고 어디서도 이름이 안 나오는 멤버). 사용: python Tools/Audit/dead.py
# 휴리스틱이므로 지우기 전에 반드시 Assets 전체(씬, Plugins 포함)를 grep 할 것.
import os,re,sys,collections
_base=os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','..','Assets'))
roots=[os.path.join(_base,'Scripts'),os.path.join(_base,'Tests')]
files={}
for R in roots:
  for r,d,f in os.walk(R):
    for x in f:
      if x.endswith('.cs'): files[os.path.join(r,x)]=open(os.path.join(r,x),encoding='utf-8-sig').read()
def strip(s):
  s=re.sub(r'/\*.*?\*/','',s,flags=re.S); s=re.sub(r'//[^\n]*','',s); return s
code={k:strip(v) for k,v in files.items()}
alltext='\n'.join(code.values())
words=collections.Counter(re.findall(r'[A-Za-z_][A-Za-z0-9_]*',alltext))
# also count in non-cs assets (java plugins, scenes)? strings in code already included
unity={'Awake','Start','Update','LateUpdate','FixedUpdate','OnGUI','OnEnable','OnDisable','OnDestroy','OnApplicationQuit','OnApplicationFocus','OnApplicationPause','OnValidate','Reset','Main','ToString','Equals','GetHashCode','Dispose','OnPostprocessBuild','OnPreprocessBuild','callbackOrder','OnPostGenerateGradleAndroidProject','Compare','CompareTo','MoveNext','Current','GetEnumerator'}
decl=re.compile(r'^\s*(?:\[[^\]]*\]\s*)*((?:public|private|internal|protected|static|readonly|const|override|virtual|abstract|sealed|async|extern|unsafe|new|partial)\s+)+[\w<>\[\],\.\? ]+?\s+([A-Za-z_]\w*)\s*(\(|=|;|\{|=>)',re.M)
out=[]
for k,s in code.items():
  if '/Tests/' in k: continue
  for m in decl.finditer(s):
    name=m.group(2); mods=m.group(0)
    if name in unity or 'override' in mods or 'extern' in mods: continue
    if words[name]<=1:
      line=s[:m.start()].count('\n')+1
      out.append((os.path.relpath(k,roots[0]),line,name,mods.strip()[:90]))
for o in sorted(out): print(*o,sep=' | ')
print(len(out),file=sys.stderr)
