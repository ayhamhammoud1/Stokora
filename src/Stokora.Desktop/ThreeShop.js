function createThreeShop(canvas,stage,options){
 const renderer=new THREE.WebGLRenderer({canvas,antialias:true,alpha:true,powerPreference:"default"});
 renderer.setPixelRatio(Math.min(window.devicePixelRatio||1,1.5));
 renderer.shadowMap.enabled=true;
 renderer.shadowMap.type=THREE.PCFSoftShadowMap;
 renderer.outputEncoding=THREE.sRGBEncoding;
 renderer.toneMapping=THREE.NoToneMapping;

 const scene=new THREE.Scene();
 const camera=new THREE.OrthographicCamera(-1,1,1,-1,0.1,100);
 const camTarget=new THREE.Vector3(0,1.72,0);
 let yaw=Math.PI*0.25,pitch=0.595,targetYaw=yaw,targetPitch=pitch;
 const baseYaw=Math.PI*0.25,basePitch=0.595;

 function resize(){
  const w=stage.clientWidth||440,h=stage.clientHeight||360,aspect=w/h;
  // Fit the entire diagonal of the 8.44 × 8.24 base, even when rotated.
  const frustum=Math.max(13.2,12.95/aspect);
  camera.left=(-frustum*aspect)/2;camera.right=(frustum*aspect)/2;
  camera.top=frustum/2;camera.bottom=-frustum/2;
  camera.updateProjectionMatrix();
  renderer.setSize(w,h,false);
 }
 resize();
 const observer=new ResizeObserver(resize);
 observer.observe(stage);

 let dragging=false,lastX=0,lastY=0;
 canvas.addEventListener("pointerdown",e=>{dragging=true;lastX=e.clientX;lastY=e.clientY;canvas.setPointerCapture(e.pointerId)});
 canvas.addEventListener("pointermove",e=>{
  if(dragging){
   const dx=e.clientX-lastX,dy=e.clientY-lastY;lastX=e.clientX;lastY=e.clientY;
   targetYaw=Math.max(baseYaw-0.52,Math.min(baseYaw+0.52,targetYaw-dx*0.0055));
   targetPitch=Math.max(0.38,Math.min(0.86,targetPitch+dy*0.0045));
  }else{
   const r=canvas.getBoundingClientRect(),nx=(e.clientX-r.left)/r.width-0.5,ny=(e.clientY-r.top)/r.height-0.5;
   targetYaw=baseYaw-nx*0.1;targetPitch=basePitch+ny*0.05;
  }
 });
 for(const event of ["pointerup","pointercancel","lostpointercapture"])
  canvas.addEventListener(event,()=>{dragging=false});
 canvas.addEventListener("pointerleave",()=>{if(!dragging){targetYaw=baseYaw;targetPitch=basePitch}});
 canvas.addEventListener("dblclick",()=>{targetYaw=baseYaw;targetPitch=basePitch});

 function makeFloorTexture(){
  const c=document.createElement("canvas");c.width=c.height=512;const g=c.getContext("2d");
  g.fillStyle="#ded6fa";g.fillRect(0,0,512,512);const step=64;
  for(let y=0;y<512;y+=step)for(let x=0;x<512;x+=step){g.fillStyle=((x/step+y/step)%2===0)?"#e8e2ff":"#dad1fa";g.fillRect(x+2,y+2,step-4,step-4)}
  g.strokeStyle="rgba(102,86,174,0.34)";g.lineWidth=2;
  for(let i=0;i<=512;i+=step){g.beginPath();g.moveTo(i,0);g.lineTo(i,512);g.stroke();g.beginPath();g.moveTo(0,i);g.lineTo(512,i);g.stroke()}
  const tex=new THREE.CanvasTexture(c);tex.encoding=THREE.sRGBEncoding;tex.anisotropy=4;return tex;
 }
 function makeSignTexture(){
  const c=document.createElement("canvas");c.width=512;c.height=256;const g=c.getContext("2d");
  const grd=g.createLinearGradient(0,0,512,256);grd.addColorStop(0,"#7960ee");grd.addColorStop(1,"#4e3ab5");
  g.fillStyle=grd;g.fillRect(0,0,512,256);g.strokeStyle="rgba(255,255,255,0.42)";g.lineWidth=10;g.strokeRect(14,14,484,228);
  g.fillStyle="#ffffff";g.font="800 104px Segoe UI, sans-serif";g.textAlign="center";g.textBaseline="middle";
  g.shadowColor="rgba(220,210,255,0.7)";g.shadowBlur=18;g.fillText("Stokora",256,132);
  const tex=new THREE.CanvasTexture(c);tex.encoding=THREE.sRGBEncoding;tex.anisotropy=4;return tex;
 }
 const posCanvas=document.createElement("canvas");posCanvas.width=256;posCanvas.height=160;
 const posCtx=posCanvas.getContext("2d"),posTex=new THREE.CanvasTexture(posCanvas);posTex.encoding=THREE.sRGBEncoding;
 let lastScreen="";
 function updatePosScreen(boost,flash){
  const key=Math.round(boost*30)+":"+Math.round(flash*30);
  if(key===lastScreen)return;
  lastScreen=key;
  posCtx.fillStyle="#0e2238";posCtx.fillRect(0,0,256,160);
  const bg=posCtx.createLinearGradient(0,0,256,160);bg.addColorStop(0,"#15c4c4");bg.addColorStop(1,"#0d7490");
  posCtx.fillStyle=bg;posCtx.fillRect(10,10,236,140);
  const heights=[38,62,50,84+34*boost];
  for(let i=0;i<4;i++){posCtx.fillStyle=i===3?"#b5fff2":"rgba(255,255,255,0.88)";posCtx.fillRect(30+i*50,134-heights[i],30,heights[i])}
  if(flash>0.05){posCtx.fillStyle=`rgba(255,255,255,${flash*0.65})`;posCtx.fillRect(10,10,236,140)}
  posTex.needsUpdate=true;
 }
 updatePosScreen(0,0);

 function makeBadgeTexture(text,bg){
  const c=document.createElement("canvas");c.width=160;c.height=80;const g=c.getContext("2d");
  g.fillStyle=bg;g.beginPath();g.roundRect(8,12,144,56,28);g.fill();
  g.strokeStyle="rgba(255,255,255,0.85)";g.lineWidth=4;g.stroke();
  g.fillStyle="#ffffff";g.font="800 34px Segoe UI, sans-serif";g.textAlign="center";g.textBaseline="middle";g.fillText(text,80,42);
  const tex=new THREE.CanvasTexture(c);tex.encoding=THREE.sRGBEncoding;tex.anisotropy=4;return tex;
 }

 const hemiLight=new THREE.HemisphereLight(0xd9d2ff,0x3b2f6e,0.5);scene.add(hemiLight);
 const sunLight=new THREE.DirectionalLight(0xfff5e8,0.85);sunLight.position.set(-10,16,9);sunLight.castShadow=true;
 sunLight.shadow.mapSize.set(1024,1024);sunLight.shadow.camera.near=2;sunLight.shadow.camera.far=40;
 sunLight.shadow.camera.left=-8.5;sunLight.shadow.camera.right=8.5;sunLight.shadow.camera.top=8.5;sunLight.shadow.camera.bottom=-8.5;
 sunLight.shadow.bias=-0.0005;sunLight.shadow.normalBias=0.025;scene.add(sunLight);
 const rimLight=new THREE.DirectionalLight(0x9b8cff,0.45);rimLight.position.set(10,9,-8);scene.add(rimLight);
 const lampLight1=new THREE.PointLight(0xffc970,2.5,8.5,1.5);lampLight1.position.set(-2.9,3.0,-1.6);scene.add(lampLight1);
 const lampLight2=new THREE.PointLight(0xffc970,2.3,8.5,1.5);lampLight2.position.set(-2.9,3.0,1.5);scene.add(lampLight2);
 const shelfLight=new THREE.PointLight(0xffd288,1.9,7.2,1.45);shelfLight.position.set(-0.6,2.3,-2.2);scene.add(shelfLight);
 const posGlowLight=new THREE.PointLight(0x38f6e8,1.35,4.5,1.8);posGlowLight.position.set(2.3,1.9,-0.5);scene.add(posGlowLight);
 const signGlowLight=new THREE.PointLight(0xa794ff,1.25,5.2,1.6);signGlowLight.position.set(2.4,2.4,-3.1);scene.add(signGlowLight);

 const shop=new THREE.Group();scene.add(shop);
 const mat=(hex,rough=0.55,metal=0.05,extra={})=>new THREE.MeshStandardMaterial({color:hex,roughness:rough,metalness:metal,...extra});
 const floorMat=new THREE.MeshStandardMaterial({map:makeFloorTexture(),color:0xffffff,roughness:0.48,metalness:0.05});
 const plinthMat=mat(0x5b46c4,0.45,0.1),wallMat=mat(0xeae4ff,0.76,0.02),trimMat=mat(0x5235d7,0.44,0.1);
 const woodMat=mat(0xe59953,0.56,0.04),metalMat=mat(0x474a82,0.34,0.55);
 const glassMat=new THREE.MeshPhysicalMaterial({color:0x5acfff,roughness:0.1,metalness:0.06,transparent:true,opacity:0.73,clearcoat:1.0});
 const ledStripMat=new THREE.MeshStandardMaterial({color:0xffe4a8,emissive:0xffc864,emissiveIntensity:1.6,roughness:0.2});
 const rimLedMat=new THREE.MeshStandardMaterial({color:0x9b8bff,emissive:0x7e68ff,emissiveIntensity:1.4,roughness:0.2});

 function addBox(parent,w,h,d,x,y,z,material,cast=true,recv=true){
  const m=new THREE.Mesh(new THREE.BoxGeometry(w,h,d),material);
  m.position.set(x,y,z);m.castShadow=cast;m.receiveShadow=recv;parent.add(m);return m;
 }

 const islandShadowCanvas=document.createElement("canvas");islandShadowCanvas.width=islandShadowCanvas.height=256;
 const sg=islandShadowCanvas.getContext("2d"),sGrad=sg.createRadialGradient(128,128,15,128,128,120);
 sGrad.addColorStop(0,"rgba(10,6,38,0.55)");sGrad.addColorStop(0.65,"rgba(10,6,38,0.22)");sGrad.addColorStop(1,"rgba(10,6,38,0)");
 sg.fillStyle=sGrad;sg.fillRect(0,0,256,256);
 const islandShadow=new THREE.Mesh(new THREE.PlaneGeometry(11.6,11.6),new THREE.MeshBasicMaterial({map:new THREE.CanvasTexture(islandShadowCanvas),transparent:true,depthWrite:false}));
 islandShadow.rotation.x=-Math.PI/2;islandShadow.position.set(0.2,-0.78,0.2);shop.add(islandShadow);

 addBox(shop,8.4,0.36,8.2,0,-0.36,0,plinthMat,true,true);
 addBox(shop,8.44,0.04,8.24,0,-0.18,0,rimLedMat,false,false);
 addBox(shop,8.4,0.18,8.2,0,-0.09,0,floorMat,false,true);
 for(let i=0;i<3;i++)addBox(shop,1.9,0.015,0.1,0.2,0.008,3.0+i*0.2,trimMat,false,true);

 addBox(shop,8.3,4.1,0.28,0,2.05,-3.95,wallMat,true,true);
 addBox(shop,0.28,4.1,5.9,-4.05,2.05,-1.12,wallMat,true,true);
 addBox(shop,8.36,0.12,0.34,0,4.14,-3.95,trimMat,true,true);
 addBox(shop,0.34,0.12,5.98,-4.05,4.14,-1.12,trimMat,true,true);
 addBox(shop,0.14,0.14,5.2,-3.86,0.55,-1.1,wallMat,true,true);
 addBox(shop,0.1,3.15,5.15,-3.89,2.15,-1.1,metalMat,false,true);
 for(let j=0;j<3;j++){
  const wz=-2.75+j*1.65;addBox(shop,0.06,2.85,1.46,-3.85,2.15,wz,glassMat,false,false);
  const glint=new THREE.Mesh(new THREE.PlaneGeometry(0.18,1.6),new THREE.MeshBasicMaterial({color:0xffffff,transparent:true,opacity:0.24,side:THREE.DoubleSide}));
  glint.position.set(-3.81,2.35,wz);glint.rotation.y=Math.PI/2;glint.rotation.x=0.42;shop.add(glint);
 }

 const lampBulbMats=[];
 for(const lz of [-1.6,1.5]){
  const cord=new THREE.Mesh(new THREE.CylinderGeometry(0.025,0.025,0.85,8),metalMat);cord.position.set(-3.1,3.85,lz);shop.add(cord);
  const shade=new THREE.Mesh(new THREE.SphereGeometry(0.28,20,14,0,Math.PI*2,0,Math.PI*0.58),mat(0xf6a94e,0.32,0.25));shade.position.set(-3.1,3.32,lz);shade.castShadow=true;shop.add(shade);
  const bMat=new THREE.MeshStandardMaterial({color:0xfff3c4,emissive:0xffd070,emissiveIntensity:2.0,roughness:0.2});lampBulbMats.push(bMat);
  const bulb=new THREE.Mesh(new THREE.SphereGeometry(0.14,14,12),bMat);bulb.position.set(-3.1,3.24,lz);shop.add(bulb);
 }

 const awningGroup=new THREE.Group(),awningWhite=mat(0xf6f4ff,0.52,0.02),awningViolet=mat(0x5434da,0.48,0.05),stripW=8.15/14;
 for(let i=0;i<14;i++){
  const ax=-3.95+stripW*(i+0.5),aMat=i%2===0?awningViolet:awningWhite;
  const slat=new THREE.Mesh(new THREE.BoxGeometry(stripW-0.012,0.09,1.48),aMat);slat.position.set(ax,4.02,-3.22);slat.rotation.x=0.29;slat.castShadow=slat.receiveShadow=true;awningGroup.add(slat);
  const lip=new THREE.Mesh(new THREE.CylinderGeometry(stripW*0.48,stripW*0.48,0.09,14),aMat);lip.rotation.x=Math.PI/2;lip.position.set(ax,3.77,-2.52);lip.castShadow=true;awningGroup.add(lip);
 }
 const fairyMats=[];
 for(let i=0;i<8;i++){
  const fm=new THREE.MeshStandardMaterial({color:0xfff0be,emissive:0xffca6b,emissiveIntensity:1.8});fairyMats.push(fm);
  const fb=new THREE.Mesh(new THREE.SphereGeometry(0.065,10,10),fm);fb.position.set(-3.4+i*0.98,3.63,-2.56);awningGroup.add(fb);
 }
 shop.add(awningGroup);

 addBox(shop,2.42,1.5,0.14,2.45,2.25,-3.76,trimMat,true,true);
 const signFaceMat=new THREE.MeshStandardMaterial({map:makeSignTexture(),emissive:0x7660e8,emissiveMap:makeSignTexture(),emissiveIntensity:0.45,roughness:0.35});
 const signFace=new THREE.Mesh(new THREE.PlaneGeometry(2.32,1.4),signFaceMat);signFace.position.set(2.45,2.25,-3.685);shop.add(signFace);

 const shelfGroup=new THREE.Group();shop.add(shelfGroup);
 addBox(shelfGroup,4.65,3.25,0.12,-1.25,1.68,-3.72,mat(0xd3d8f8,0.6,0.1),true,true);
 for(const sx of [-3.52,-1.25,1.02])addBox(shelfGroup,0.1,3.25,0.95,sx,1.625,-3.28,metalMat,true,true);

 function makeParcel(size,colorHex=0xebb474){
  const g=new THREE.Group(),h=size*0.85;
  addBox(g,size,h,size,0,h/2,0,mat(colorHex,0.7,0.02));
  addBox(g,size*0.2,0.015,size+0.01,0,h+0.006,0,mat(0xf6f6ff,0.4,0.05),false);
  addBox(g,size*0.2,h*0.34,0.015,0,h*0.82,size/2+0.005,mat(0xf6f6ff,0.4,0.05),false);
  addBox(g,size*0.36,h*0.24,0.014,-size*0.24,h*0.36,size/2+0.006,mat(0xffffff,0.5,0.02),false);
  return g;
 }
 function makeShoppingBag(colorHex,scale=1){
  const g=new THREE.Group(),w=0.44*scale,h=0.54*scale,d=0.24*scale;
  addBox(g,w,h,d,0,h/2,0,mat(colorHex,0.48,0.04));
  const handleMat=mat(colorHex,0.4,0.1);
  for(const side of [-1,1]){const handle=new THREE.Mesh(new THREE.TorusGeometry(w*0.24,0.022*scale,8,16,Math.PI),handleMat);handle.position.set(0,h,side*d*0.32);g.add(handle)}
  const dot=new THREE.Mesh(new THREE.CircleGeometry(0.065*scale,16),mat(0xffffff,0.4,0));dot.position.set(0,h*0.52,d/2+0.006);g.add(dot);return g;
 }
 function makeBottle(colorHex){
  const g=new THREE.Group(),body=new THREE.Mesh(new THREE.CylinderGeometry(0.15,0.16,0.44,14),mat(colorHex,0.3,0.08));
  body.position.y=0.22;body.castShadow=true;g.add(body);
  const cap=new THREE.Mesh(new THREE.CylinderGeometry(0.08,0.09,0.1,12),metalMat);cap.position.y=0.48;g.add(cap);
  const label=new THREE.Mesh(new THREE.CylinderGeometry(0.155,0.16,0.17,14),mat(0xffffff,0.5,0));label.position.y=0.22;g.add(label);return g;
 }

 const productColors=[0xf8446d,0x6842dc,0xff880c,0x08b897,0xebe6ff,0x6754dc,0xf8446d];
 let restockedParcel=null;const shelfLedMats=[];
 for(let k=0;k<3;k++){
  const sy=0.28+k*1.05;addBox(shelfGroup,4.7,0.11,1.05,-1.25,sy,-3.26,woodMat,true,true);
  const slm=ledStripMat.clone();shelfLedMats.push(slm);addBox(shelfGroup,4.4,0.03,0.05,-1.25,sy+0.98,-3.55,slm,false,false);
  for(let j=0;j<7;j++){
   const px=-3.15+j*0.63,col=productColors[(j+k*3)%productColors.length];
   const item=k===2?makeShoppingBag(col,0.85):k===1?makeBottle(col):makeParcel(0.46,col);
   item.position.set(px,sy+0.055,-3.12);shelfGroup.add(item);if(k===0&&j===5)restockedParcel=item;
  }
 }

 const tableG=new THREE.Group();tableG.position.set(-2.3,0,0.65);
 addBox(tableG,1.55,0.78,2.05,0,0.39,0,wallMat,true,true);addBox(tableG,1.72,0.12,2.22,0,0.84,0,woodMat,true,true);
 const stackCols=[0xf8446d,0xffffff,0x6842dc];
 for(let i=0;i<3;i++){addBox(tableG,1.02,0.12,0.58,0,0.96+i*0.125,-0.42,mat(stackCols[i],0.6,0.02));addBox(tableG,0.16,0.125,0.6,0,0.96+i*0.125,-0.42,mat(0xffffff,0.5,0),false)}
 const tb1=makeShoppingBag(0x08b897,1.0);tb1.position.set(-0.32,0.9,0.55);tableG.add(tb1);
 const tb2=makeShoppingBag(0xff880c,0.88);tb2.position.set(0.36,0.9,0.58);tableG.add(tb2);shop.add(tableG);

 const plantLeafGroups=[];
 function addPlant(x,z,sc=1){
  const pg=new THREE.Group();pg.position.set(x,0,z);pg.scale.setScalar(sc);
  const pot=new THREE.Mesh(new THREE.CylinderGeometry(0.36,0.26,0.56,18),mat(0xe6e2fc,0.5,0.05));pot.position.y=0.28;pot.castShadow=pot.receiveShadow=true;pg.add(pot);
  const rim=new THREE.Mesh(new THREE.TorusGeometry(0.35,0.035,8,20),mat(0xffffff,0.45,0.05));rim.rotation.x=Math.PI/2;rim.position.y=0.56;pg.add(rim);
  const soil=new THREE.Mesh(new THREE.CircleGeometry(0.31,16),mat(0x523c57,0.9,0));soil.rotation.x=-Math.PI/2;soil.position.y=0.55;pg.add(soil);
  const leaves=new THREE.Group();leaves.position.y=0.52;const leafCols=[0x1f9c7a,0x2ebd8f,0x5fdca4];
  for(let i=0;i<8;i++){
   const ang=(i/8)*Math.PI*2,leaf=new THREE.Mesh(new THREE.SphereGeometry(0.22,10,8),mat(leafCols[i%3],0.45,0.04));
   leaf.scale.set(0.62,1.75,0.22);leaf.position.set(Math.cos(ang)*0.24,0.34+(i%2)*0.1,Math.sin(ang)*0.24);
   leaf.rotation.z=-Math.cos(ang)*0.52;leaf.rotation.x=Math.sin(ang)*0.52;leaf.castShadow=true;leaves.add(leaf);
  }
  pg.add(leaves);plantLeafGroups.push(leaves);shop.add(pg);
 }
 addPlant(-3.0,-1.05,0.85);addPlant(-3.2,2.85,1.05);addPlant(3.69,0.57,0.78);

 const counterG=new THREE.Group();counterG.position.set(2.15,0,-0.7);
 addBox(counterG,2.85,0.98,1.05,0,0.49,0,trimMat,true,true);
 for(let i=0;i<11;i++)addBox(counterG,0.07,0.82,0.08,-1.25+i*0.25,0.49,0.54,mat(0x9a89ff,0.4,0.1),false);
 addBox(counterG,3.05,0.14,1.25,0,1.04,0,woodMat,true,true);
 addBox(counterG,0.56,0.06,0.34,0.78,1.14,0.02,metalMat);addBox(counterG,0.14,0.36,0.12,0.78,1.32,-0.02,metalMat);
 const monHousing=addBox(counterG,0.84,0.56,0.09,0.78,1.62,0.04,metalMat);monHousing.rotation.x=-0.14;
 const monScreen=new THREE.Mesh(new THREE.PlaneGeometry(0.74,0.46),new THREE.MeshStandardMaterial({map:posTex,emissive:0x3ef7e6,emissiveMap:posTex,emissiveIntensity:0.7,roughness:0.2}));
 monScreen.position.set(0.78,1.62,0.095);monScreen.rotation.x=-0.14;counterG.add(monScreen);
 const laserMat=new THREE.MeshBasicMaterial({color:0x52ffe8,transparent:true,opacity:0,side:THREE.DoubleSide,depthWrite:false});
 const laserBeam=new THREE.Mesh(new THREE.ConeGeometry(0.28,0.95,16,1,true),laserMat);laserBeam.position.set(0.15,1.36,0.1);laserBeam.rotation.z=1.05;counterG.add(laserBeam);
 shop.add(counterG);

 function createCharacter(shirtHex,role){
  const rootG=new THREE.Group(),skinMat=mat(0xffba88,0.55,0.02),shirtMat=mat(shirtHex,0.52,0.04),pantsMat=mat(0x2e3166,0.65,0.04),shoeMat=mat(0xffffff,0.4,0.05),hairMat=mat(0x36213e,0.6,0.05);
  const legs=[];
  for(const side of [-1,1]){
   const hip=new THREE.Group();hip.position.set(side*0.14,0.52,0);
   const leg=new THREE.Mesh(new THREE.CylinderGeometry(0.085,0.075,0.44,12),pantsMat);leg.position.y=-0.22;leg.castShadow=true;hip.add(leg);
   const shoe=new THREE.Mesh(new THREE.BoxGeometry(0.15,0.1,0.25),shoeMat);shoe.position.set(0,-0.47,0.045);shoe.castShadow=true;hip.add(shoe);
   rootG.add(hip);legs.push(hip);
  }
  const body=new THREE.Group();body.position.y=0.52;rootG.add(body);
  const torso=new THREE.Mesh(new THREE.CylinderGeometry(0.2,0.25,0.54,16),shirtMat);torso.position.y=0.28;torso.castShadow=true;body.add(torso);
  const shoulders=new THREE.Mesh(new THREE.SphereGeometry(0.21,16,12),shirtMat);shoulders.position.y=0.52;shoulders.scale.set(1.15,0.55,0.9);body.add(shoulders);
  if(role==="cashier"){addBox(body,0.34,0.36,0.04,0,0.22,0.22,trimMat,false);addBox(body,0.16,0.05,0.05,0,0.3,0.23,mat(0xffffff,0.5,0),false)}
  const arms=[];
  for(const side of [-1,1]){
   const sh=new THREE.Group();sh.position.set(side*0.27,0.48,0);
   const arm=new THREE.Mesh(new THREE.CylinderGeometry(0.068,0.058,0.38,12),shirtMat);arm.position.y=-0.18;arm.castShadow=true;sh.add(arm);
   const hand=new THREE.Mesh(new THREE.SphereGeometry(0.072,12,10),skinMat);hand.position.y=-0.39;sh.add(hand);body.add(sh);arms.push(sh);
  }
  const headG=new THREE.Group();headG.position.y=0.84;body.add(headG);
  const head=new THREE.Mesh(new THREE.SphereGeometry(0.24,20,18),skinMat);head.castShadow=true;headG.add(head);
  const hairCap=new THREE.Mesh(new THREE.SphereGeometry(0.257,20,16,0,Math.PI*2,0,Math.PI*0.46),hairMat);hairCap.position.y=0.02;hairCap.rotation.x=-0.23;headG.add(hairCap);
  const hairBack=new THREE.Mesh(new THREE.SphereGeometry(0.22,16,14),hairMat);hairBack.position.set(0,0.01,-0.09);headG.add(hairBack);
  if(role==="buyer"){const bun=new THREE.Mesh(new THREE.SphereGeometry(0.13,14,12),hairMat);bun.position.set(0,0.22,-0.16);bun.castShadow=true;headG.add(bun)}
  else if(role==="staff"){const cap=new THREE.Mesh(new THREE.SphereGeometry(0.255,18,12,0,Math.PI*2,0,Math.PI*0.5),trimMat);cap.position.y=0.06;headG.add(cap);const visor=new THREE.Mesh(new THREE.CylinderGeometry(0.22,0.22,0.03,16,1,false,-0.8,1.6),trimMat);visor.position.set(0,0.07,0.14);headG.add(visor)}
  // Distinct silhouettes, faces and clothing read even at login-window scale.
  headG.scale.setScalar(1.12);
  headG.position.y=0.87;
  const eyeMat=mat(0x211530,0.45,0);
  const blush=mat(0xff8177),collar=mat(0xffffff);
  function oval(parent,x,y,z,w,h,d,material){
   const mesh=new THREE.Mesh(new THREE.SphereGeometry(1,10,8),material);
   mesh.scale.set(w,h,d);mesh.position.set(x,y,z);parent.add(mesh);return mesh;
  }
  for(const side of [-1,1]){
   oval(headG,.235*side,-.02,0,.044,.055,.042,skinMat);
   oval(headG,.124*side,-.068,.193,.035,.018,.014,blush);
   oval(headG,.202*side,.046,.114,.036,.090,.036,hairMat);
   if(role!=="staff")oval(headG,.082*side,.148,.158,.125,.069,.063,hairMat).rotation.z=side*.3;
   const shoe=legs[side===1?1:0].children[1];
   oval(shoe,0,.006,.105,.079,.047,.055,shoeMat);
   oval(body,side*.088,.53,.166,.11,.052,.052,collar).rotation.z=side*.36;
   if(role==="cashier")addBox(body,.056,.30,.043,side*.147,.39,.177,trimMat,false);
  }
  const smile=new THREE.Mesh(new THREE.TorusGeometry(.049,.009,5,12,Math.PI*.77),eyeMat);
  smile.position.set(0,-.069,.213);smile.rotation.z=Math.PI*1.115;headG.add(smile);
  if(role==="buyer"){
   const band=new THREE.Mesh(new THREE.TorusGeometry(.116,.026,6,14),mat(0xffbb23));
   band.position.set(0,.175,-.139);band.rotation.x=1.05;headG.add(band);
   oval(body,0,.26,0,.275,.27,.25,shirtMat);
  }else if(role==="staff"){
   addBox(body,.15,.077,.036,.082,.395,.21,collar,false);
  }else{
   const fringe=oval(headG,-.09,.14,.17,.14,.061,.076,hairMat);
   fringe.rotation.z=.35;
  }
  const shadow=new THREE.Mesh(new THREE.PlaneGeometry(1.3,.88),
    new THREE.MeshBasicMaterial({map:islandShadow.material.map,transparent:true,opacity:.68,depthWrite:false}));
  shadow.rotation.x=-Math.PI/2;shadow.position.y=.013;rootG.add(shadow);
  rootG.scale.setScalar(role==="cashier"?1.32:1.16);
  for(const side of [-1,1]){const eyeMesh=new THREE.Mesh(new THREE.SphereGeometry(0.032,10,10),eyeMat);eyeMesh.position.set(side*0.085,-0.006,0.224);headG.add(eyeMesh)}
  return{root:rootG,legs,arms,body,head:headG};
 }

 const staff=createCharacter(0x08b897,"staff");shop.add(staff.root);
 const carriedParcel=makeParcel(0.48,0xebb474);shop.add(carriedParcel);
 const cashier=createCharacter(0xf4f1ff,"cashier");cashier.root.position.set(1.96,0,-1.75);shop.add(cashier.root);
 const buyer=createCharacter(0xf8446d,"buyer");shop.add(buyer.root);
 const saleBag=makeShoppingBag(0xf8446d,1.05);shop.add(saleBag);

 const coins=[],coinMat=mat(0xffc94d,0.24,0.72,{emissive:0x8a5200,emissiveIntensity:0.25});
 for(let i=0;i<3;i++){const coin=new THREE.Mesh(new THREE.CylinderGeometry(0.16,0.16,0.045,20),coinMat);coin.rotation.x=Math.PI/2;coin.visible=false;shop.add(coin);coins.push(coin)}
 const restockBadge=new THREE.Sprite(new THREE.SpriteMaterial({map:makeBadgeTexture("+12","#14ad8d"),transparent:true,opacity:0}));
 restockBadge.scale.set(0.95,0.48,1);restockBadge.position.set(0.0,1.6,-2.9);shop.add(restockBadge);

 const chartCard=new THREE.Group();chartCard.position.set(2.9,5.45,-1.42);chartCard.rotation.y=Math.PI*0.25;
 const cardBackMat=new THREE.MeshStandardMaterial({color:0x222654,roughness:0.25,metalness:0.08,transparent:true,opacity:0.94});
 chartCard.add(new THREE.Mesh(new THREE.BoxGeometry(2.15,1.4,0.08),cardBackMat));
 const cardBorderMat=new THREE.LineBasicMaterial({color:0xb9aaff,transparent:true,opacity:0.75});
 chartCard.add(new THREE.LineSegments(new THREE.EdgesGeometry(new THREE.BoxGeometry(2.16,1.41,0.09)),cardBorderMat));
 const chartBars=[],barTargets=[0.24,0.46,0.34,0.62,0.86];
 for(let i=0;i<5;i++){
  const isLast=i===4,bMat=new THREE.MeshStandardMaterial({color:isLast?0x18c99a:0x7a65e8,emissive:isLast?0x109673:0x4e3cb5,emissiveIntensity:0.38,roughness:0.32});
  const bm=new THREE.Mesh(new THREE.BoxGeometry(0.22,1,0.1),bMat);bm.position.set(-0.68+i*0.34,-0.45,0.09);chartCard.add(bm);chartBars.push(bm);
 }
 const trendCurve=new THREE.CatmullRomCurve3([new THREE.Vector3(-0.74,-0.05,0.16),new THREE.Vector3(-0.34,0.18,0.16),new THREE.Vector3(-0.02,0.06,0.16),new THREE.Vector3(0.42,0.42,0.16),new THREE.Vector3(0.76,0.48,0.16)]);
 chartCard.add(new THREE.Mesh(new THREE.TubeGeometry(trendCurve,24,0.032,8,false),new THREE.MeshStandardMaterial({color:0x19d9a4,emissive:0x13b588,emissiveIntensity:0.7,roughness:0.25})));
 shop.add(chartCard);

 const pCount=24,pGeo=new THREE.BufferGeometry(),pPos=new Float32Array(pCount*3);
 for(let i=0;i<pCount;i++){pPos[i*3]=(Math.random()-0.5)*10;pPos[i*3+1]=0.6+Math.random()*4.8;pPos[i*3+2]=(Math.random()-0.5)*9}
 pGeo.setAttribute("position",new THREE.BufferAttribute(pPos,3));
 const pMat=new THREE.PointsMaterial({color:0xffe9b5,size:0.11,transparent:true,opacity:0.55});
 const dust=new THREE.Points(pGeo,pMat);shop.add(dust);

 const smooth=v=>{const u=Math.max(0,Math.min(1,v));return u*u*(3-2*u)},lerp=(a,b,k)=>a+(b-a)*k;
 const dayWall=new THREE.Color(0xeae4ff),nightWall=new THREE.Color(0x373168);
 const dayFloorTint=new THREE.Color(0xffffff),nightFloorTint=new THREE.Color(0x514c96);
 const dayCard=new THREE.Color(0xfbfaff),nightCard=new THREE.Color(0x202454);
 const dayBorder=new THREE.Color(0x5235d7),nightBorder=new THREE.Color(0xb9aaff);
 const daySunCol=new THREE.Color(0xfff4e8),nightSunCol=new THREE.Color(0x6d78f2);
 const dayHemiSky=new THREE.Color(0xf7f5ff),nightHemiSky=new THREE.Color(0x554ca6);
 const dayHemiGnd=new THREE.Color(0xb3a3e8),nightHemiGnd=new THREE.Color(0x161238);

 const render=(seconds,snapMix=false)=>{
  yaw+=(targetYaw-yaw)*0.08;pitch+=(targetPitch-pitch)*0.08;
  const dist=19.5;
  camera.position.set(camTarget.x+Math.sin(yaw)*Math.cos(pitch)*dist,camTarget.y+Math.sin(pitch)*dist,camTarget.z+Math.cos(yaw)*Math.cos(pitch)*dist);
  camera.lookAt(camTarget);

  const targetNight=options.night?1:0;
  options.nightMix=snapMix?targetNight:options.nightMix+(targetNight-options.nightMix)*0.1;
  const n=options.nightMix;

  hemiLight.color.lerpColors(dayHemiSky,nightHemiSky,n);hemiLight.groundColor.lerpColors(dayHemiGnd,nightHemiGnd,n);hemiLight.intensity=lerp(0.59,0.32,n);
  sunLight.color.lerpColors(daySunCol,nightSunCol,n);sunLight.intensity=lerp(0.91,0.34,n);rimLight.intensity=lerp(0.22,0.46,n);
  lampLight1.intensity=lerp(0.03,1.65,n);lampLight2.intensity=lerp(0.03,1.55,n);shelfLight.intensity=lerp(0.04,1.48,n);
  posGlowLight.intensity=lerp(0.04,1.1,n);signGlowLight.intensity=lerp(0.0,1.35,n);
  wallMat.color.lerpColors(dayWall,nightWall,n);floorMat.color.lerpColors(dayFloorTint,nightFloorTint,n);
  cardBackMat.color.lerpColors(dayCard,nightCard,n);cardBorderMat.color.lerpColors(dayBorder,nightBorder,n);
  signFaceMat.emissiveIntensity=lerp(0.05,0.68,n);rimLedMat.emissiveIntensity=lerp(0.06,1.65,n);
  lampBulbMats.forEach(m=>m.emissiveIntensity=lerp(0.15,2.45,n));
  fairyMats.forEach(m=>m.emissiveIntensity=lerp(0.1,2.25,n));
  shelfLedMats.forEach(m=>m.emissiveIntensity=lerp(0.04,1.85,n));
  pMat.opacity=lerp(0.15,0.65,n);

  const t=seconds%15;
  plantLeafGroups.forEach((lg,idx)=>{lg.rotation.z=Math.sin(seconds*1.4+idx)*0.035});
  dust.position.y=Math.sin(seconds*0.8)*0.14;

  const walk=smooth(t/3.3)-smooth((t-4.5)/3.1),staffZ=3.25-4.95*walk,staffMoving=Math.min(1,walk*9,(1-walk)*9),staffPhase=Math.sin(t*9.5)*staffMoving;
  const staffVis=smooth((7.7-t)/0.8)*smooth((t+0.05)/0.7);
  staff.root.visible=staffVis>0.02;staff.root.position.set(0.0,0,staffZ);staff.root.rotation.y=Math.PI*(1-smooth((t-3.94)/.68))+.13;
  staff.head.rotation.x=.16*Math.sin(Math.PI*walk);
  staff.legs[0].rotation.x=staffPhase*0.47;staff.legs[1].rotation.x=-staffPhase*0.47;staff.body.position.y=0.52+Math.abs(staffPhase)*0.05;
  const holding=t<3.7?1:0;staff.arms[0].rotation.x=holding?-1.05:-staffPhase*0.45;staff.arms[1].rotation.x=holding?-1.05:staffPhase*0.45;
  if(t<3.7&&staff.root.visible){carriedParcel.visible=true;const drop=smooth((t-3.25)/0.45);carriedParcel.position.set(0.0,lerp(0.89,0.335,drop),staffZ-0.56-drop*0.86);restockedParcel.visible=false}
  else{carriedParcel.visible=false;restockedParcel.visible=true}

  const badgeAlpha=smooth((t-3.65)/0.3)*(1-smooth((t-4.8)/0.65));
  restockBadge.material.opacity=badgeAlpha;restockBadge.position.y=1.35+smooth((t-3.65)/1.3)*0.85;

  const scanFlash=smooth((t-7.15)/0.16)*(1-smooth((t-7.62)/0.24)),sellReach=smooth((t-7.55)/0.55)-smooth((t-9.0)/0.6);
  cashier.head.rotation.y=.37-.58*sellReach+.065*Math.sin(t*2);
  cashier.head.rotation.x=.08+.15*sellReach;
  cashier.arms[0].rotation.x=-0.25-sellReach*0.95;cashier.arms[1].rotation.x=-0.25-sellReach*0.95;
  laserMat.opacity=scanFlash*0.52;
  updatePosScreen(smooth((t-7.35)/0.45)*(1-smooth((t-13.5)/0.7)),scanFlash);

  const buyerProg=smooth((t-3.7)/3.4)-smooth((t-9.85)/3.9),buyerZ=4.1-3.55*buyerProg,buyerX=1.1+0.85*buyerProg;
  const buyerMoving=Math.min(1,(1-buyerProg)*9,buyerProg*9),buyerPhase=Math.sin(t*9)*buyerMoving;
  buyer.root.visible=buyerProg>0.01;buyer.root.position.set(buyerX,0,buyerZ);buyer.root.rotation.y=2.87*(1-smooth((t-9.36)/.69))+.22;
  buyer.head.rotation.y=.21*Math.sin(t*1.12);
  buyer.head.rotation.x=-.13*buyerProg;
  buyer.legs[0].rotation.x=buyerPhase*0.48;buyer.legs[1].rotation.x=-buyerPhase*0.48;buyer.body.position.y=0.52+Math.abs(buyerPhase)*0.045;
  buyer.arms[0].rotation.x=-sellReach*0.85-buyerPhase*0.35;buyer.arms[1].rotation.x=-sellReach*0.85+buyerPhase*0.35;

  if(t<8.15||t>14.3){saleBag.visible=true;saleBag.position.set(1.65,1.12,-0.58);saleBag.rotation.y=0}
  else if(buyer.root.visible){saleBag.visible=true;const pass=smooth((t-8.15)/1.0);saleBag.position.set(lerp(1.65,buyerX+0.39,pass),lerp(1.12,0.12,pass)+0.48*Math.sin(Math.PI*pass),lerp(-0.58,buyerZ+0.1,pass));saleBag.rotation.y=pass*0.35}
  else saleBag.visible=false;

  coins.forEach((c,idx)=>{const q=(t-7.5-idx*0.22)/1.45;if(q>0&&q<1){c.visible=true;c.position.set(1.7+idx*0.3,1.45+q*2.1,-0.55);c.rotation.z=seconds*5+idx;c.scale.setScalar(Math.sin(q*Math.PI))}else c.visible=false});

  const cardAlpha=smooth((t-8.6)/0.55)-smooth((t-13.85)/0.7);
  chartCard.visible=cardAlpha>0.01;
  if(chartCard.visible){
   chartCard.scale.setScalar(0.65+0.25*cardAlpha);
   chartCard.rotation.y=yaw;
   chartCard.position.y=5.76+0.35*cardAlpha+Math.sin(seconds*2.4)*0.08;
   chartBars.forEach((bm,idx)=>{const h=Math.max(0.02,barTargets[idx]*smooth((t-8.95-idx*0.12)/0.5));bm.scale.y=h;bm.position.y=-0.48+h/2});
  }
  renderer.render(scene,camera);
 };
 return {render, dispose(){
  observer.disconnect();
  renderer.dispose();
  if(!renderer.getContext().isContextLost())renderer.forceContextLoss();
 }};
}
