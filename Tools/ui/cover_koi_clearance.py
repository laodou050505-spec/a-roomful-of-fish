"""封面锦鲤路线的净空搜索（11-26）：把 CoverView 的几何（三片纸的位置 / 大小 / 角度、纸带中心线与宽度、挂签区）照搬过来，
鱼按“身长 × 0.2 倍粗”的胶囊算，KD 树求最近距离。改了封面排版要重跑：python3 Tools/ui/cover_koi_clearance.py（当前路线见 CoverView.P）。"""
import numpy as np, itertools, math
from scipy.spatial import cKDTree
def eul(yaw, pitch, roll):            # Unity: Y * X * Z（先 Z 再 X 再 Y），角度
    y, p, r = map(math.radians, (yaw, pitch, roll))
    Ry = np.array([[math.cos(y),0,math.sin(y)],[0,1,0],[-math.sin(y),0,math.cos(y)]])
    Rx = np.array([[1,0,0],[0,math.cos(p),-math.sin(p)],[0,math.sin(p),math.cos(p)]])
    Rz = np.array([[math.cos(r),-math.sin(r),0],[math.sin(r),math.cos(r),0],[0,0,1]])
    return Ry @ Rx @ Rz
ZH = [(0.27,0.29,(-0.19,0,-0.1),14,-6),(0.2,0.23,(0.02,0.14,0.02),-5,4),(0.21,0.24,(0.2,-0.04,0.12),-16,-3)]
EN = [(0.31,0.095,(-0.07,0.13,-0.07),10,4),(0.09,0.08,(-0.19,0.02,-0.02),6,-8),(0.36,0.2,(0.05,-0.035,0.05),-9,-2.5)]
RX, RZ, BAND = 0.46, 0.36, 0.07; Tilt = eul(0, -24, 10)
TH0 = 0.35; TH1 = TH0 + 2*math.pi*0.89
def rib(th): return Tilt @ np.array([RX*math.cos(th), 0.035*math.sin(2*th+0.6)-0.02, RZ*math.sin(th)])
ribpts = np.array([rib(t) for t in np.linspace(TH0, TH1, 500)])
def rect_pts(pieces):                  # 每片纸采样成点云（4 mm 网格）
    out = []
    for w,h,pos,yaw,roll in pieces:
        R = eul(yaw, 0, roll); u = np.linspace(-w/2, w/2, int(w/0.004)+2); v = np.linspace(-h/2, h/2, int(h/0.004)+2)
        U, V = np.meshgrid(u, v); P = np.stack([U.ravel(), V.ravel(), np.zeros(U.size)], 1) @ R.T + np.array(pos); out.append(P)
    return np.concatenate(out)
OBS = {k: rect_pts(v) for k, v in (('zh', ZH), ('en', EN))}
def ribbon_band():
    pts = []
    for t in np.linspace(TH0, TH1, 260):
        c = rib(t); tg = rib(t+0.01) - rib(t-0.01); tg /= np.linalg.norm(tg)
        up0 = Tilt @ np.array([0,1,0.]); ang = math.radians(math.sin(t*1.5)*22)
        # Rodrigues 绕切线转
        up = up0*math.cos(ang) + np.cross(tg, up0)*math.sin(ang) + tg*np.dot(tg, up0)*(1-math.cos(ang))
        for s in np.linspace(-0.5, 0.5, 6): pts.append(c + up*BAND*s)
    return np.array(pts)
RB = ribbon_band()
def path(prm, a, i):
    A, B, C, y0, z0, ph = prm
    return np.stack([A*np.sin(a), y0 + B*np.sin(2*a+ph) + i*0.03, C*np.sin(a)*np.cos(a) + z0], -1)
TREE = {}
def clearance(prm, lang):
    if lang not in TREE: TREE[lang] = cKDTree(np.concatenate([OBS[lang], RB]))
    tree = TREE[lang]; best = 9
    for i, L in ((0, 0.14), (1, 0.11)):   # CoverView 里两条鱼的身长
        a = np.linspace(0, 2*math.pi, 240, endpoint=False) + i*math.pi*0.5
        P = path(prm, a, i); Pn = path(prm, a+0.01, i); F = (Pn-P); F /= np.linalg.norm(F, axis=1, keepdims=True)
        rr = 0.2*L; off = np.linspace(-L/2, L/2, 9)
        S = (P[:,None,:] + off[None,:,None]*F[:,None,:]).reshape(-1, 3)
        d, _ = tree.query(S); best = min(best, d.min() - rr)
        low = (S[:,1] - rr < -0.16) & (np.abs(S[:,0]) < 0.4) & (S[:,2] < -0.15)
        if low.any(): best = min(best, -0.01)
    return best
# 现在用的路线（CoverView.P）：沿纸带那个倾斜平面的椭圆
def path(prm, a, i):
    rx, rz, h, b, dy = prm
    loc = np.stack([rx*np.cos(a), h + b*np.sin(2*a) + i*dy, rz*np.sin(a)], -1)
    return loc @ eul(0, -14, 10).T   # CoverView.KoiTilt
PRM = (0.4, 0.3, 0.14, 0.02, 0.035)
c = min(clearance(PRM, 'zh'), clearance(PRM, 'en'))
print(f"锦鲤离封面上最近的东西 {c*100:.1f} cm（要求 ≥ 2 cm）", "合格" if c >= 0.02 else "不合格")
