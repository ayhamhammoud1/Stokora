function createClassicShop(canvas,options){
const ctx=canvas.getContext("2d");
function project(x,y,z){return [250+(x-y)*22,131+(x+y)*11-z*24]}
function face(points,fill,edge){
 ctx.beginPath();points.forEach(([x,y],i)=>i?ctx.lineTo(x,y):ctx.moveTo(x,y));ctx.closePath();
 ctx.fillStyle=fill;ctx.fill();
 if(edge){ctx.strokeStyle=edge;ctx.lineWidth=.54;ctx.stroke()}
}
const pearl=["#f9f9ff","#bcc3f5","#9396d7"],indigo=["#a597ff","#7462d7","#4a43a6"],metal=["#7374ac","#474a80","#292b61"],mint=["#b5fff7","#40d6d5","#159cae"],amber=["#ffdfa0","#f8a64b","#df7242"],carton=["#ffe5bd","#ecb577","#cc844f"];
function box(x,y,z,w,d,h,p){
 const a=project(x,y,z+h),b=project(x+w,y,z+h),c=project(x+w,y+d,z+h),e=project(x,y+d,z+h);
 const bottom=project(x+w,y+d,z);
 face([e,c,bottom,project(x,y+d,z)],p[1]);
 face([b,c,bottom,project(x+w,y,z)],p[2]);
 face([a,b,c,e],p[0],"#ffffff52");
}
function shadow(x,y,z,w,d,alpha=.2){
 const [u,v]=project(x,y,z);ctx.save();ctx.translate(u,v);ctx.scale(w,d*.52);
 const gradient=ctx.createRadialGradient(0,0,0,0,0,25);
 gradient.addColorStop(0,"rgba(27,15,91,"+alpha+")");gradient.addColorStop(1,"rgba(27,15,91,0)");
 ctx.fillStyle=gradient;ctx.fillRect(-25,-25,50,50);ctx.restore()
}
function glow(x,y,z,r,color){
 const [u,v]=project(x,y,z),f=ctx.createRadialGradient(u,v,0,u,v,r);
 f.addColorStop(0,color);f.addColorStop(1,color.slice(0,7)+"00");ctx.fillStyle=f;ctx.fillRect(u-r,v-r,2*r,2*r)
}
function parcel(x,y,z,s,p=carton){
 const h=s*.86;
 box(x,y,z,s,s,h,p);
 box(x+.41*s,y,z+h,.18*s,s,.014,pearl);
 box(x+.41*s,y+s,z+h*.66,.18*s,.01,h*.34,pearl);
 box(x+s,y+.15*s,z+.22*s,.012,.4*s,.23*s,pearl);
 for(let i=0;i<3;i++)box(x+s+.015,y+(.21+.09*i)*s,z+.26*s,.01,.028*s,.14*s,metal)
}
const rose=["#ffd7de","#ff879b","#d95677"],wood=["#fff1d9","#efc7a0","#cb946f"];
const white=["#ffffff","#eeeaff","#c6c0ea"],green=["#84f2ca","#32bc96","#178375"];
const smooth=v=>{const u=Math.max(0,Math.min(1,v));return u*u*(3-2*u)};
function line(a,b,color,width){
 ctx.beginPath();ctx.moveTo(...a);ctx.lineTo(...b);ctx.lineCap="round";
 ctx.lineWidth=width;ctx.strokeStyle=color;ctx.stroke()
}
function oval(u,v,w,h,color,rotation=0){
 ctx.fillStyle=color;ctx.beginPath();ctx.ellipse(u,v,w,h,rotation,0,Math.PI*2);ctx.fill()
}
function bead(u,v,r,p,h=r){
 const gradient=ctx.createRadialGradient(u-r*.36,v-h*.52,0,u,v,r*1.14);
 gradient.addColorStop(0,p[0]);gradient.addColorStop(.66,p[1]);gradient.addColorStop(1,p[2]);
 oval(u,v,r,h,gradient)
}
function plant(x,y,size){
 shadow(x,y,0,size,size,.42);
 const [u,v]=project(x,y,0);
 ctx.save();ctx.translate(u,v);ctx.scale(size,size);
 oval(0,-3,10,5,"#ada9e3");
 face([[-10,-3],[10,-3],[13,-22],[-13,-22]],"#e3e0fa");
 oval(0,-22,13,6,"#fff");oval(0,-22,10,4,"#695070");
 for(let j=0;j<9;j++){
 const theta=(j-4)*.29, length=15+10*(j%3)/2;
 const dx=Math.sin(theta)*length,dy=-22-Math.cos(theta)*length;
 line([0,-21],[dx,dy],"#198c80",1.7);
 oval(dx,dy,4.6,11,["#2dad8a","#40c99a","#74e7ae"][j%3],theta)}
 ctx.restore()
}
function bag(x,y,z,p,scale=1){
 const w=.72*scale,d=.42*scale,h=.82*scale;
 box(x-w/2,y-d/2,z,w,d,h,p);
 for(const offset of [-1,1]){
 const [u,v]=project(x,y+offset*d*.39,z+h);
 ctx.beginPath();ctx.moveTo(u-w*5,v-w*2.5);ctx.bezierCurveTo(u-w*5,v-12*scale,u+w*5,v-10*scale,u+w*5,v+w*2.5);
 ctx.strokeStyle=p[2];ctx.lineWidth=1.7;ctx.stroke()}
 const [u,v]=project(x,y+d/2,z+h*.48);
 oval(u,v,3.2*scale,3.6*scale,"#ffffffce",-.4)
}
function person(x,y,shirt,hair,motion,facing,arms,role){
 const [u,v]=project(x,y,0),bob=Math.abs(motion)*1.8;
 const skin=["#ffe3c0","#f5b28f","#ca755b"];
 shadow(x,y,0,1.16,.83,.46);
 ctx.save();ctx.translate(u,v-bob);
 const stride=motion*5;
 for(const side of [-1,1]){
 const foot=side*(5+stride),lift=Math.max(0,side*motion)*3;
 line([side*4,-21],[foot,-4-lift],metal[2],7);
 oval(foot+facing*1.5,-3-lift,5.2,3.2,"#f6f3ff")}
 bead(0,-28,11,shirt,14);
 if(role==="cashier"){
 line([-5,-37],[-5,-20],indigo[2],2);line([5,-37],[5,-20],indigo[2],2);
 ctx.fillStyle=indigo[1];ctx.fillRect(-7,-32,14,13);
 ctx.fillStyle="#fff";ctx.fillRect(-4,-30,6,2)}
 for(const side of [-1,1]){
 const hand=[side*11+facing*arms*8-side*stride*.6,-20-arms*9+side*stride*.6];
 line([side*8,-34],hand,shirt[1],6.6);bead(hand[0],hand[1],3.4,skin)}
 if(role==="buyer")bead(-facing*8,-46,8,hair,12);
 bead(0,-47,11,skin,11.8);
 bead(-facing*1.1,-53,11.8,hair,8.5);
 bead(-facing*8,-48,4.5,hair,7.5);
 if(role==="buyer")bead(-facing*5,-60,5.8,hair);
 if(facing!==2){
 for(const eye of [-1,1])oval(facing*4+eye*3.5,-46,1.15,1.65,"#382343");
 line([facing*4-1.4,-42],[facing*4+1.2,-41.5],"#a45454",1)}
 if(role==="staff"){bead(0,-56,11.7,indigo,6.5);oval(7,-53,9,2.5,"#7163df",-.2)}
 ctx.restore()
}
function draw(seconds){
 const t=seconds%15,night=options.night;
 ctx.setTransform(2.2,0,0,2.2,0,0);ctx.clearRect(0,0,500,382);ctx.lineJoin="round";
 const wall=night?["#7574be","#48497f","#34366c"]:white;
 const trim=night?["#b3aaff","#7667dc","#574ea0"]:indigo;
 const floor=night?["#69649a","#494579","#393464"]:["#f7efff","#b7abe6","#9586d9"];
 const light=night?"#ffdf96":"#fff8da";
 const hair=["#805276","#493152","#27203d"];
 shadow(5,5,-1,9.4,6.9,.55);
 box(0,0,-.54,10,9.7,.38,trim);
 box(0,0,-.17,10,9.7,.17,floor);
 for(let i=1;i<10;i++){
 const col=night?"#ffffff1c":"#8373be28";
 line(project(i,0,0),project(i,9.7,0),col,.85);
 line(project(0,i,0),project(10,i,0),col,.85)}
 box(.1,.15,0,9.68,.3,4.92,wall);
 box(.15,.22,0,.28,6.84,4.92,wall);
 box(.43,.48,.53,.08,6.12,3.95,night?metal:pearl);
 for(let j=0;j<3;j++){
 const y=.7+j*1.94;
 box(.52,y,.79,.05,1.78,3.5,night?["#7774f1","#4f448d","#292956"]:["#defcff","#acccf6","#9ed9f7"]);
 line(project(.59,y+.32,3.4),project(.59,y+1.23,2.25),"#ffffff59",3);
 line(project(.59,y+.32,2.89),project(.59,y+.95,2.09),"#ffffff45",1.8)}
 box(.17,.25,4.9,.4,6.94,.13,trim);
 box(.46,.65,.55,.37,6.36,.16,white);
 for(const y of [2,5.8]){
 line(project(1.2,y,5.32),project(1.2,y,4.32),metal[1],1.6);
 const [u,v]=project(1.2,y,4.19);
 bead(u,v,9,amber,7);oval(u,v+4,9.7,3.9,light);
 glow(1.2,y,3.94,night?47:20,night?"#ffcd75ed":"#ffffcc99")}
 box(.74,.48,.08,5.42,.86,3.8,night?metal:pearl);
 for(let k=0;k<3;k++){
 const z=.23+1.19*k;
 box(.72,.54,z,5.46,1.29,.13,wood);
 for(let j=0;j<7;j++){
 const x=1+j*.71,p=[rose,indigo,amber,mint,white,indigo,rose][(j+k*3)%7];
 if(k===0&&j===5&&t<3.7)continue;
 if(k===2){bag(x+.24,1.42,z+.14,p,.76);continue}
 if(k===1){
 box(x,1.01,z+.14,.48,.52,.63,p);box(x+.09,1.11,z+.77,.31,.31,.14,metal);
 box(x+.05,1.54,z+.32,.38,.01,.2,white)
 }else parcel(x,1.04,z+.14,.57,p)}
 if(night)glow(3.3,1.7,z+.92,59,"#ffd8915e")}
 for(const x of [.73,3.42,6.05])box(x,1.7,0,.12,.13,3.84,wall);
 box(6.47,.46,1.51,2.99,.09,2.25,trim);
 const [signX,signY]=project(7.98,.58,2.64);
 ctx.save();ctx.translate(signX,signY);ctx.transform(1,.5,0,1,0,0);
 ctx.fillStyle="#fff";ctx.font="bold 14px Segoe UI, sans-serif";ctx.textAlign="center";ctx.fillText("Stokora",0,4);ctx.restore();
 for(let i=0;i<14;i++){
 const x=.12+i*.69,p=i%2?white:trim;
 const a=project(x,.17,5.12),b=project(x+.7,.17,5.12),c=project(x+.7,1.54,4.65),d=project(x,1.54,4.65);
 face([a,b,c,d],p[0]);
 const [u,v]=d;
 ctx.beginPath();ctx.moveTo(...c);ctx.lineTo(u,v);ctx.bezierCurveTo(u,v+14,u+15,v+21,u+15,v+7.6);
 ctx.fillStyle=p[1];ctx.fill()}
 for(let j=0;j<8;j++){
 const x=.86+j*1.17;
 oval(...project(x,1.58,4.4),1.65,1.65,light);
 if(night)glow(x,1.58,4.4,14,"#ffd092d9")}
 plant(1.14,3.13,.82);
 // The aisle passes in front of the display table.
 shadow(2.05,5.64,0,2.2,2.3,.34);
 box(1.03,4.41,.07,1.85,2.54,.95,wall);
 box(.94,4.29,1.02,2.03,2.76,.12,wood);
 for(let j=0;j<3;j++){
 box(1.23,4.67,1.14+j*.14,1.33,.72,.135,[rose,white,indigo][j]);
 box(1.54,4.65,1.14+j*.14,.18,.76,.145,white)}
 bag(1.52,6.25,1.14,mint);bag(2.4,6.28,1.14,amber,.87);
 const walk=smooth(t/3.3)-smooth((t-4.5)/3.1);
 const staffY=8.43-5.53*walk;
 const step=Math.sin(t*10)*Math.min(1,walk*9,(1-walk)*9);
 ctx.globalAlpha=.99*smooth((7.7-t)/.9)*smooth((t+.03)/.8);
 person(4.21,staffY,mint,hair,step,t<4.5?1:-1,t<3.7?.76:0,"staff");
 if(t<3.7)parcel(4.13,staffY-.75,.99-.55*smooth((t-3.27)/.43),.78,carton);
 ctx.globalAlpha=1;
 const sell=smooth((t-7.1)/.64)-smooth((t-8.6)/.65);
 person(7.77,2.27,white,hair,0,-1,.18+.74*sell,"cashier");
 shadow(7.63,3.78,0,2.63,1.58,.44);
 box(5.96,3.11,.08,3.36,1.26,1.17,trim);
 for(let i=0;i<12;i++)box(6.04+i*.27,4.37,.2,.058,.05,.89,indigo);
 box(5.85,3.01,1.25,3.6,1.54,.16,wood);
 box(8.09,3.52,1.41,.77,.41,.08,metal);
 box(8.36,3.62,1.49,.19,.15,.42,metal);
 box(7.98,3.61,1.8,1,.13,.7,metal);
 box(8.06,3.75,1.88,.84,.02,.54,mint);
 for(let i=0;i<3;i++)box(8.17+i*.21,3.78,1.94,.11,.02,.12+i*.09,white);
 if(night)glow(8.45,3.83,2.1,30,"#43fff3aa");
 const buyer=smooth((t-3.7)/3.55)-smooth((t-10)/3.95);
 const buyerY=9.56-4.03*buyer,buyerX=5.79+1.22*buyer;
 const paid=t>=8.68;
 if(t<8.68||t>14.36){
 ctx.globalAlpha=t>14.36?smooth((t-14.36)/.6):1;
 bag(6.62,3.78,1.43,rose,1.02);
 ctx.globalAlpha=1}
 if(buyer>0){
 ctx.globalAlpha=Math.min(1,buyer*8);
 person(buyerX,buyerY,rose,hair,Math.sin(t*9)*Math.min(1,(1-buyer)*9),t<10?1:-1,sell,"buyer");
 if(paid){
 const pass=smooth((t-8.68)/1.12);
 bag(6.62+(buyerX+.61-6.62)*pass,3.78+(buyerY-3.82)*pass,1.43+.58*Math.sin(Math.PI*pass)-pass*(1.22-.08*Math.sin(9*t)),rose,1.05)}
 ctx.globalAlpha=1}
 plant(.98,8.14,1.02);plant(9.32,5.51,.88);
 for(let j=0;j<3;j++)box(4.13,8.26+j*.22,.01,2.32,.095,.014,indigo);
 if(night){glow(1.45,5.22,1.54,79,"#ffda905c");glow(7.45,3.4,1.84,71,"#b89aff44")}
 for(let j=0;j<3;j++){
 const q=(t-7.5-j*.25)/1.55;
 if(q<=0||q>=1)continue;
 const [u,v]=project(7.4+j*.34,3.8,1.7+q*2.9);
 ctx.globalAlpha=Math.sin(q*Math.PI);bead(u,v,8,amber);oval(u,v,4.9,5.5,"#ffda6b");ctx.globalAlpha=1}
 const chart=smooth((t-9)/.62)-smooth((t-13.6)/.74);
 if(chart>0){
 ctx.save();ctx.globalAlpha=chart;ctx.translate(374,42-15*chart+Math.sin(t*3)*2);
 ctx.shadowBlur=16;ctx.shadowColor="#20136566";ctx.fillStyle=night?"#252956":"#ffffff";
 ctx.beginPath();ctx.roundRect(0,0,91,61,12);ctx.fill();ctx.shadowBlur=0;
 for(let j=0;j<5;j++){
 const height=[9,17,13,24,34][j]*smooth((t-9.3-j*.15)/.56);
 ctx.fillStyle=j===4?"#20cda1":"#a99aff";ctx.fillRect(12+j*14,51-height,9,height)}
 const path=[[13,30],[30,19],[44,24],[65,10],[75,10]];
 for(let j=1;j<path.length;j++)line(path[j-1],path[j],"#23bd9a",2.6);
 line([68,5],[75,10],"#23bd9a",2.6);line([69,16],[75,10],"#23bd9a",2.6);ctx.restore()}
}


return draw;
}
