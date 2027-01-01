# Obrazy testowe kodow QR: te same dane dla starego i nowego odczytu. python3 obrazy.py folder ile
import sys, os, json, numpy as np, cv2, zxingcpp
od, ile = sys.argv[1], int(sys.argv[2]); os.makedirs(od, exist_ok=True)
g = np.random.default_rng(int(sys.argv[3]) if len(sys.argv) > 3 else 20270101); lista = []
def tresc(k):
    tok = ''.join(g.choice(list('0123456789ABCDEF'), 32)); ip = f'192.168.{g.integers(256)}.{g.integers(1,255)}:47322'
    if k % 3 == 0: return f'paker-transfer://receive/v1/{1798800000+g.integers(9999)}/{tok}/{ip},10.0.{g.integers(256)}.{g.integers(1,255)}:47322'
    return f'paker-transfer://receive/v1/{1798800000+g.integers(9999)}/{tok}/{ip}'
RODZ = ['prosty','obrot','perspektywa','rozmycie','szum','gradient','maly','ekran','pogiety','trudny','blisko','odblask']
for i in range(ile):
    r = RODZ[i % len(RODZ)]; t = tresc(i // len(RODZ))
    lev = ['L','M','Q'][g.integers(3)]
    kod = np.array(zxingcpp.write_barcode_to_image(zxingcpp.create_barcode(t, zxingcpp.BarcodeFormat.QRCode, ec_level=lev), scale=1, add_quiet_zones=False)).astype(np.uint8)
    if kod.ndim == 3: kod = kod[...,0]
    n = kod.shape[0]; w, h = [(960,720),(1280,720),(720,1280),(640,480)][g.integers(4)]
    S = 12; karta = cv2.copyMakeBorder(np.kron(kod, np.ones((S,S),np.uint8)), 4*S,4*S,4*S,4*S, cv2.BORDER_CONSTANT, value=255); K = karta.shape[0]
    modul = {'maly': g.uniform(2.0,3.2), 'blisko': min(w,h)/(n+8)*0.97}.get(r, g.uniform(3.2, max(3.4, min(w,h)*0.85/(n+8))))
    a = g.uniform(0, 2*np.pi) if r in ('obrot','trudny','szum') else g.uniform(-0.15,0.15)
    if r in ('prosty','blisko'): a = 0
    b = modul*(n+8)/2; rog = np.array([[-b,-b],[b,-b],[b,b],[-b,b]]); rot = np.array([[np.cos(a),-np.sin(a)],[np.sin(a),np.cos(a)]]); rog = rog @ rot.T
    if r in ('perspektywa','trudny'): rog *= 1 + g.uniform(-0.22,0.12,(4,1))
    zas = np.abs(rog).max(0); sr = np.array([w/2,h/2]) + g.uniform(-1,1,2)*np.maximum(0, np.array([w/2,h/2])-zas)
    M = cv2.getPerspectiveTransform(np.float32([[0,0],[K,0],[K,K],[0,K]]), np.float32(rog+sr))
    tlo = cv2.resize(g.integers(60,200,(h//40+2,w//40+2)).astype(np.uint8),(w,h),interpolation=cv2.INTER_CUBIC) if r != 'prosty' else np.full((h,w),255,np.uint8)
    cz, bi = (0,255) if r in ('prosty','blisko') else (g.integers(5,70), g.integers(170,250))
    kk = (cz + karta.astype(np.float32)/255*(bi-cz))
    sk = 3; M2 = np.diag([sk,sk,1]) @ M
    war = cv2.warpPerspective(kk, M2, (w*sk,h*sk), flags=cv2.INTER_LINEAR); ma = cv2.warpPerspective(np.ones_like(kk), M2, (w*sk,h*sk))
    war = cv2.resize(war,(w,h),interpolation=cv2.INTER_AREA); ma = cv2.resize(ma,(w,h),interpolation=cv2.INTER_AREA); ob = war + (1-ma)*tlo
    X, Y = np.meshgrid(np.arange(w,dtype=np.float32), np.arange(h,dtype=np.float32))
    if r == 'pogiety': f = g.uniform(0,6.28); A = modul*g.uniform(0.5,1.5); ob = cv2.remap(ob.astype(np.float32), X+A*np.sin(Y/(b*0.7)+f).astype(np.float32), Y+A*np.cos(X/(b*0.8)+f).astype(np.float32), cv2.INTER_LINEAR, borderMode=cv2.BORDER_REPLICATE)
    if r in ('gradient','trudny'): ob = ob*(0.35+0.65*(X/w if g.random()<.5 else Y/h))
    if r == 'odblask': cx, cy = sr + g.uniform(-.5,.5,2)*b; ob = ob + 190*np.exp(-((X-cx)**2+(Y-cy)**2)/(2*(b*g.uniform(.15,.35))**2))
    if r == 'rozmycie': ob = cv2.GaussianBlur(ob,(0,0),modul*g.uniform(0.3,0.75))
    elif r not in ('prosty','blisko'): ob = cv2.GaussianBlur(ob,(0,0),g.uniform(0.4,1.1))
    if r == 'ekran': ob = ob*(1+0.12*np.sin(X*g.uniform(.5,2.5)+Y*g.uniform(.1,1)))
    if r == 'szum': ob = ob + g.normal(0,g.uniform(10,45),ob.shape)
    elif r not in ('prosty','blisko'): ob = ob + g.normal(0,g.uniform(1,6),ob.shape)
    f = os.path.join(od, f'{i:05d}.y'); np.clip(ob,0,255).astype(np.uint8).tofile(f); lista.append(dict(t='d',f=os.path.abspath(f),w=w,h=h,r=r,s=t))
for i in range(40): # bez kodu: nic nie moze zostac "odczytane"
    w,h = 960,720; ob = cv2.resize(g.integers(0,255,(h//(3+i%20),w//(3+i%20))).astype(np.uint8),(w,h),interpolation=cv2.INTER_NEAREST if i%2 else cv2.INTER_CUBIC)
    f = os.path.join(od,f'tlo{i}.y'); ob.tofile(f); lista.append(dict(t='d',f=os.path.abspath(f),w=w,h=h,r='bez kodu',s=None))
open(os.path.join(od,'lista.txt'),'w').write('\n'.join(json.dumps(x) for x in lista)+'\n')
