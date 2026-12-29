import numpy as np
from PIL import Image, ImageDraw
d=np.genfromtxt('map.csv',delimiter=','); im=Image.new('RGB',(1600,900),'white'); g=ImageDraw.Draw(im); col=['#2aa','#6b2','#262','#c93','#888']
s=.17
for i in range(0,len(d)-4,4):
    p=lambda j:(450+d[j,0]*s,450-d[j,2]*s); g.line([p(i),p(i+4)],fill='red' if abs(d[i,4])<150 else col[int(d[i,5])],width=3)
for i in range(0,3200,4): 
    q=d[2000:5200]; c=q[:,[0,2]].mean(0); p=lambda j:(1200+(q[j,0]-c[0])*.2,300-(q[j,2]-c[1])*.2)
    if i+4<3200: g.line([p(i),p(i+4)],fill='red' if abs(q[i,4])<150 else col[int(q[i,5])],width=3)
y=d[:8000,1]; g.line([(900+i*.08,880-y[i]*2.5) for i in range(0,8000,10)],fill='black')
im.save('map.png')
