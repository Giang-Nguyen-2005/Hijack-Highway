"""P03-B: offline sensitivity analysis. Python 3.10+, no Unity or live saves."""
from pathlib import Path
import re, random, statistics, math
from collections import Counter

ROOT = Path(__file__).resolve().parents[1]
S = ROOT / 'Assets/_Project/Scripts'
def read(path):
    return (S/path).read_text(encoding='utf-8-sig')

cars=sorted(int(x) for f in (ROOT/'Assets/Resources/Data').glob('*.asset')
            for x in re.findall(r'unlockPriceCoins:\s*(\d+)',f.read_text(encoding='utf8')) if int(x))
assert len(cars)==7
upgrade=read('Gameplay/Managers/CasualUpgradeHelper.cs')
assert '150 + rank * 100 + rank * rank * 300' in upgrade and '5 * ranks' in upgrade
assert 'Mathf.Min(paidInterval, 4)' in read('Gameplay/Environment/HighwayZoneDirector.cs')
prices=[150+100*r+300*r*r for r in range(9)]
stunts=[x*k for x in (3200,1200,1600,2400) for k in (1,2,3)]
skins=sorted(int(c) for i,c in re.findall(r'new\("([^"]+)","[^"]+","[^"]+",(\d+),',read('Gameplay/Player/RunnerLooks.cs'))
             if i in ('ember','chicken','rabbit'))
assert len(skins)==3
budget=sum(cars)+3*sum(prices)+sum(stunts)+sum(skins)
# name, median m, seconds per 1km, pickups/km, catches/km, near misses/km,
# smashes/km, perfect chance, link chance, fever share
groups = [('New',160,62,40,10,4,2,.08,.25,.04),
          ('Regular',650,52,70,15,8,5,.20,.55,.16),
          ('Expert',2000,45,100,18,12,8,.35,.75,.28)]
N=32
def milestones(m,cap):
    n=m//220
    k=min(n,cap)
    return 20*n+15*(k*(k+1)//2+(n-k)*k)+50*(m//1000)

def sample(g,rng):
    _,median,pace,rate,h,n,s,crit,link,fever=g
    m=max(30,min(8000,round(rng.lognormvariate(math.log(median),.55))))
    def count(freq):
        return int(freq*m/1000*rng.uniform(.65,1.35)+rng.random())
    coins,hits,near,smash=map(count,[rate,h,n,s])
    chain=best=perfect=combo=0
    for _ in range(hits):
        chain=chain+1 if rng.random()<link else 1
        best=max(best,chain)
        good=int(rng.random()<crit)
        perfect+=good
        combo+=rng.choices([1,7,11],[60,30,10])[0]+4+2*min(chain-1,5)+8*good+(chain if chain in (3,5,8) else 0)
    totals=[m,hits,near,perfect,hits,smash]
    return 12+pace*m/1000,totals,best,(coins,combo,4*near+8*smash+15*count(1.5))

def mission(done,stats,chain):
    m,h,n,p,a,_=stats
    t=min(6,1+done//6)
    v,goal,prize=[(h,4+2*t,40+15*t),(n,3+2*t,45+15*t),(m,200+100*t,50+20*t),
                  (p,1+t//2,50+10*t),(chain,2+t//2,45+10*t),(a,2+t,40+10*t)][done%6]
    if t==1: goal=(3,1,200,1,2,2)[done%6]
    return prize if v>=goal else 0

def play(g,days,capture=False):
    cap=4; tiers=9
    wallet=50
    earned=Counter()
    career=[0]*6
    elapsed=runs=done=pb=idx=income=gold=0
    marks={}
    # Capture is a zero-cost sensitivity bound, not a prediction of capture time.
    shop=[('income',prices[0]),('car',0 if capture else cars[0])]
    shop+=[('income',p) for p in prices[1:]]+[('garage',0 if capture and i==1 else cars[i]) for i in range(1,7)]
    shop+=[('gold' if i<3 else 'stunt',p) for i,p in enumerate(stunts)]
    shop+=[('stat',p) for p in prices for _ in range(2)]+[('skin',p) for p in skins]
    for d,day in enumerate(days):
        daily=[0]*6
        for seconds,stats,chain,raw in day:
            runs+=1
            elapsed+=seconds
            m,h,n,p,a,s=stats
            extra=mission(done,stats,chain)
            if extra and done%6==5: extra+=400
            done+=int(extra>0)
            if done>=6: marks.setdefault("frost",elapsed/60)
            if done>=24: marks.setdefault("rogue",elapsed/60)
            if m>pb and m>=100: extra+=25+5*min(10,(m-pb)//100)
            pb=max(pb,m)
            daily=[x+y for x,y in zip(daily,stats)]
            base=(2000,20,15,5,18,10)
            for i,v in enumerate(stats):
                for mult,amt in [(1,150),(5,400),(20,800)]:
                    if career[i]<mult*base[i]<=career[i]+v: extra+=amt
                career[i]+=v
            r=min(tiers,income)
            factor=(1+.05*r)*(1+.5*g[-1])*(1+.1*gold*h/(h+1))
            sources=raw+(milestones(m,cap),)
            for k,v in zip(('road','jump','other','distance'),sources): earned[k]+=factor*v
            earned['fixed']+=extra
            wallet+=int(sum(sources)*factor)+extra
            if wallet>=prices[0] and 'first' not in marks: marks.update(first=elapsed/60,firstRun=runs)
            while idx<len(shop) and wallet>=shop[idx][1]:
                kind,price=shop[idx]
                wallet-=price
                income+=kind=='income'
                gold+=kind=='gold'
                idx+=1
                if idx==2: marks['car']=elapsed/60
                if idx==12: marks['half']=elapsed/60
                if idx==10: marks['max']=elapsed/60
                if idx==16: marks['garage']=elapsed/60
                if idx==len(shop): marks['end']=elapsed/60
            if idx==len(shop) and done>=24 and pb>=1000: marks.setdefault('full', elapsed/60)
        bonus=[25,35,40,50,60,75,125][d%7]
        jobs=0
        for slot in range(3):
            i=slot*2+((((d&7)*5)>>slot)&1)
            if daily[i]>=(800,8,6,2,6,4)[i]*(3+(d+slot)%3)//4:
                jobs+=1
                bonus+=80+20*((d+slot)%3)
        bonus+=350*(jobs==3)
        earned['fixed']+=bonus
        wallet+=bonus
        if wallet>=prices[0] and 'first' not in marks: marks.update(first=elapsed/60,firstRun=runs)
        if d==6: marks['week']=wallet
    total=earned.total()
    assert abs(total-(wallet-50+sum(p for _,p in shop[:idx])))<=runs+.01
    return dict(marks, wallet=wallet,runs=runs,minutes=elapsed/60,gpm=total*60/elapsed,**{k:100*v/total for k,v in earned.items()})

def summary(rows,key):
    vals=[r.get(key,math.inf) for r in rows]
    x=statistics.median(vals)
    return 'NA' if not math.isfinite(x) else str(round(x))
def main():
    print('cars, upgrades per branch, stunts, skins, total excluding earned looks',sum(cars),sum(prices),sum(stunts),sum(skins),budget)
    for m in (220,1000,2000,3000,6000,8000):
        print(m,milestones(m,100),milestones(m,4))
    for i,g in enumerate(groups):
        scenarios=[[],[]]
        for seed in range(N):
            rng=random.Random(30000+1000*i+seed)
            days=[]
            for d in range(120):
                day=[]
                t=0
                while t<600:
                    row=sample(g,rng)
                    day.append(row)
                    t+=row[0]
                days.append(day)
            for capture,result in enumerate(scenarios):
                result.append(play(g,days,capture))
        print(g[0], 'runs:',sum(x['runs'] for x in scenarios[0]))
        keys='minutes firstRun first car frost rogue max half garage end full gpm week wallet road jump other distance fixed'.split()
        print(*keys,'completed')
        for rows in scenarios:
            print(*(summary(rows,k) for k in keys),sum('end' in r for r in rows))
if __name__=='__main__': main()
