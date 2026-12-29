# 중복 코드 찾기. 사용: python Tools/Audit/clones.py [줄 수=6] [-i]
#   -i: 이름·숫자·문자열을 같게 보고(이름만 바꾼 복사본까지) 찾는다.
# Finds repeated blocks of >=N significant lines (whitespace-normalized; with -i identifiers/literals normalized too).
import os,re,sys,collections
N=int(sys.argv[1]) if len(sys.argv)>1 else 6
ident='-i' in sys.argv
import os.path
root=os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','..','Assets','Scripts'))
lines=[]  # (file,lineno,norm)
KW=set('if else for foreach while return new var public private static void int float bool string null true false using this base break continue switch case default readonly const class struct get set out ref in is as await async try catch finally throw'.split())
for r,d,f in os.walk(root):
  for x in sorted(f):
    if not x.endswith('.cs'): continue
    p=os.path.join(r,x); rel=os.path.relpath(p,root)
    src=open(p,encoding='utf-8-sig').read()
    src=re.sub(r'/\*.*?\*/',lambda m:'\n'*m.group(0).count('\n'),src,flags=re.S)
    for i,l in enumerate(src.split('\n'),1):
      l=re.sub(r'//.*','',l).strip()
      if not l or l in ('{','}','};','});','{ }') or l.startswith(('using ','namespace ','#','[')) or len(l)<4: continue
      n=re.sub(r'\s+',' ',l)
      if ident:
        n=re.sub(r'"(?:[^"\\]|\\.)*"','S',n); n=re.sub(r'\b\d+(\.\d+)?f?\b','0',n)
        n=re.sub(r'\b[A-Za-z_]\w*\b',lambda m:m.group(0) if m.group(0) in KW else 'X',n)
      lines.append((rel,i,n))
idx=collections.defaultdict(list)
for k in range(len(lines)-N+1):
  win=lines[k:k+N]
  if len({w[0] for w in win})>1: continue
  key='\n'.join(w[2] for w in win)
  if len(key)<N*12: continue
  idx[key].append(k)
# merge: mark each k in a group; build ranges
groups=[v for v in idx.values() if len(v)>1]
seen=set(); res=[]
for g in sorted(groups,key=lambda g:g[0]):
  if g[0] in seen: continue
  # extend
  L=N
  while True:
    ks=[k+L for k in g]
    if any(k>=len(lines) for k in ks): break
    if len({lines[k][2] for k in ks})!=1 or len({lines[k][0] for k in ks}|{lines[g[0]][0]})>len({lines[k][0] for k in g}): break
    if any(lines[k][0]!=lines[k0][0] for k,k0 in zip(ks,g)): break
    L+=1
  for k in g:
    for j in range(L): seen.add(k+j)
  res.append((L,[(lines[k][0],lines[k][1],lines[k+L-1][1]) for k in g],lines[g[0]][2]))
res.sort(key=lambda r:-r[0]*len(r[1]))
for L,locs,first in res:
  print('%d lines x%d: %s'%(L,len(locs),'; '.join('%s:%d-%d'%l for l in locs)),'|',first[:70])
