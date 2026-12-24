"""P03-A: offline sensitivity analysis. Python 3.10+, no Unity or live saves."""
from pathlib import Path
import re, random, statistics, math
from collections import Counter

ROOT = Path(__file__).resolve().parents[1]
S = ROOT / 'Assets/_Project/Scripts'
def read(path):
    return (S/path).read_text(encoding='utf-8-sig')

# Archived pre-P03-B inputs to reproduce P03-A after the rebalance.
cars=[150,200,350,550,850,1250,1800]
looks=dict(enumerate([3500,7500,15000,20000,25000,9000,12000]))
prices = [35+30*r+14*r*r for r in range(9)]
stunts = [x*k for x in (150,60,75,125) for k in (1,2,3)]
skins = sorted(c for i,c in looks.items() if i!='scout' and c)
budget = sum(cars)+3*sum(prices)+sum(stunts)+sum(skins)
# name, median m, seconds per 1km, pickups/km, catches/km, near misses/km,
# smashes/km, perfect chance, link chance, fever share
groups = [('New',160,62,40,10,4,2,.08,.25,.04),
          ('Regular',650,52,70,15,8,5,.20,.55,.16),
          ('Expert',2000,45,100,18,12,8,.35,.75,.28)]
N=120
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
    return prize if v>=goal else 0

def play(g,days,cap=100,tiers=9):
    wallet=50
    earned=Counter()
    career=[0]*6
    elapsed=runs=done=pb=idx=income=gold=0
    marks={}
    # The "flat" case pays for the same items, but strips income bonuses.
    shop=[('car',cars[0])]+[('income',p) for p in prices]+[('garage',p) for p in cars[1:]]
    shop+=[('gold' if i<3 else 'stunt',p) for i,p in enumerate(stunts)]
    shop+=[('stat',p) for p in prices for _ in range(2)]+[('skin',p) for p in skins]
    for d,day in enumerate(days):
        daily=[0]*6
        for seconds,stats,chain,raw in day:
            runs+=1
            elapsed+=seconds
            m,h,n,p,a,s=stats
            extra=mission(done,stats,chain)
            done+=int(extra>0)
            if m>pb and m>=100: extra+=25+5*min(10,(m-pb)//100)
            pb=max(pb,m)
            daily=[x+y for x,y in zip(daily,stats)]
            base=(2000,20,15,5,18,10)
            for i,v in enumerate(stats):
                for mult,amt in [(1,50),(5,100),(20,150)]:
                    if career[i]<mult*base[i]<=career[i]+v: extra+=amt
                career[i]+=v
            r=min(tiers,income)
            factor=(1+.1*(r+min(r,3)))*(1+.5*g[-1])*(1+.1*gold*h/(h+1))
            sources=raw+(milestones(m,cap),)
            for k,v in zip(('road','jump','other','distance'),sources): earned[k]+=factor*v
            earned['fixed']+=extra
            wallet+=int(sum(sources)*factor)+extra
            if wallet>=cars[0] and 'first' not in marks: marks.update(first=elapsed/60,firstRun=runs)
            while idx<len(shop) and wallet>=shop[idx][1]:
                kind,price=shop[idx]
                wallet-=price
                income+=kind=='income'
                gold+=kind=='gold'
                idx+=1
                if idx==10: marks['max']=elapsed/60
                if idx==16: marks['garage']=elapsed/60
                if idx==len(shop): marks['end']=elapsed/60
        bonus=[25,35,40,50,60,75,125][d%7]
        jobs=0
        for slot in range(3):
            i=slot*2+((((d&7)*5)>>slot)&1)
            if daily[i]>=(800,8,6,2,6,4)[i]*(3+(d+slot)%3)//4:
                jobs+=1
                bonus+=25+10*((d+slot)%3)
        bonus+=80*(jobs==3)
        earned['fixed']+=bonus
        wallet+=bonus
        if wallet>=cars[0] and 'first' not in marks: marks.update(first=elapsed/60,firstRun=runs)
        if d==6: marks['week']=wallet
    total=earned.total()
    assert abs(total-(wallet-50+sum(p for _,p in shop[:idx])))<=runs+.01
    return dict(marks, wallet=wallet,runs=runs,minutes=elapsed/60,gpm=total*60/elapsed,**{k:100*v/total for k,v in earned.items()})

def summary(rows,key):
    vals=[r.get(key,math.inf) for r in rows]
    x=statistics.median(vals)
    return 'NA' if not math.isfinite(x) else str(round(x))
def main():
    print('cars, upgrades per branch, stunts, skins, total excl Scout',sum(cars),sum(prices),sum(stunts),sum(skins),budget)
    for m in (220,1000,2000,3000,6000,8000):
        print(m,milestones(m,100),milestones(m,4))
    for i,g in enumerate(groups):
        scenarios=[[],[],[],[]]
        for seed in range(N):
            rng=random.Random(30000+1000*i+seed)
            days=[]
            for d in range(30):
                day=[]
                t=0
                while t<600:
                    row=sample(g,rng)
                    day.append(row)
                    t+=row[0]
                days.append(day)
            for result,(cap,tiers) in zip(scenarios,[(100,9),(4,9),(100,0),(4,4)]):
                result.append(play(g,days,cap,tiers))
        print(g[0], 'runs:',sum(x['runs'] for x in scenarios[0]))
        keys='minutes firstRun first max garage end gpm week wallet road jump other distance fixed'.split()
        print(*keys,'completed')
        for rows in scenarios:
            print(*(summary(rows,k) for k in keys),sum('end' in r for r in rows))
if __name__=='__main__': main()
