const balls=[];
/* legacy 入口下不要依赖另一个 classic script 的顶层 lexical binding；保留
   与 game-config.js 相同的几何量，避免某个入口漏载配置时 updBalls 整场崩溃。 */
const SHOT_BALL_RADIUS=.16,SHOT_RIM_RADIUS=.30;
function postNetVelocity(ball,vy){
  if(!ball)return new THREE.Vector3(0,Math.min(-.45,vy||-.8),0);
  const retention=clamp(Number(ball.postNetRetention)||.2,.16,.30);
  const drop=Math.min(-.45,(Number(vy)||-.8)*(.34+(ball.backspin||0)*.035));
  return new THREE.Vector3(ball.v0.x*retention,drop,ball.v0.z*retention);
}
/* 这里只修正可视自转,不改变命中/碰筐分支。后旋的定义与相机无关:
   axis = 水平出手方向 × 世界向上,因此球顶速度 omega × up 指向投手。
   不能固定减 Euler.x:换投篮点会变成前旋/侧旋,而且初始姿态会改变局部轴。
   出手轴只初始化一次;反弹后的平移不能凭空把空中后旋改成向前滚动。 */
const BALL_SPIN_UP=new THREE.Vector3(0,1,0);
function rotateBallWorld(ball,omega,dt,damping){
  if(!ball||!ball.mesh)return;
  const seconds=Math.max(0,Number(dt)||0),k=damping==null?1:Math.max(0,Number(damping)||0);
  const rate=omega.length();if(!seconds||!k||rate<1e-8)return;
  const axis=ball._spinLocalAxis||(ball._spinLocalAxis=new THREE.Vector3());
  const delta=ball._spinDelta||(ball._spinDelta=new THREE.Quaternion());
  axis.copy(omega).multiplyScalar(1/rate);
  if(ball.mesh.parent){
    const parentQ=ball._spinParentQ||(ball._spinParentQ=new THREE.Quaternion());
    ball.mesh.parent.getWorldQuaternion(parentQ);
    axis.applyQuaternion(parentQ.invert());
  }
  delta.setFromAxisAngle(axis,rate*seconds*k);
  ball.mesh.quaternion.premultiply(delta).normalize();
}
function spinBall(ball,dt,damping){
  if(!ball||!ball.mesh)return;
  if(!ball.spinOmega){
    const launch=ball.v0||ball.vel;
    const forward=new THREE.Vector3(launch&&launch.x||0,0,launch&&launch.z||0);
    if(forward.lengthSq()<1e-8)forward.set(0,0,-1);
    forward.normalize();
    const back=Number.isFinite(ball.backspin)?Math.max(0,ball.backspin):.65;
    const side=Number.isFinite(ball.sideSpin)?ball.sideSpin:0;
    ball.spinOmega=forward.cross(BALL_SPIN_UP).multiplyScalar(3.3+back*5.6);
    ball.spinOmega.y=side*2.2;
  }
  rotateBallWorld(ball,ball.spinOmega,dt,damping);
}
function rollBall(ball,dt){
  const omega=ball._rollOmega||(ball._rollOmega=new THREE.Vector3());
  omega.crossVectors(BALL_SPIN_UP,ball.vel).multiplyScalar(1/SHOT_BALL_RADIUS);
  rotateBallWorld(ball,omega,dt,1);
}
/* 回放/热身按动画时间采样,不按渲染帧数累加;慢动作与定格都保持正确后旋。 */
function poseBallSpinAtTime(ball,seconds){
  if(ball.spinStartQuaternion)ball.mesh.quaternion.copy(ball.spinStartQuaternion);
  else ball.mesh.quaternion.identity();
  spinBall(ball,seconds,1);
}
const BALL_FLOOR_PHYSICS=Object.freeze({
  y:.16,
  restitution:[.77,.67,.54],
  horizontalRetention:[.88,.82,.74],
  maxReboundSpeed:5.8,
  minReboundSpeed:1.05,
  maxBounces:3,
  rollDrag:4.6,
  rollLife:.65
});
/* A nose shove only takes over the ground roll after this shot has been scored or missed. */
function rollLooseBallByWestie(ball,dx,dz){
  if(currentScenePreset!=="christmasEve"||!window.AIBAChristmasWestie?.isLoose(ball)||!balls.includes(ball)||ball.mesh.position.y>.28)return false;
  ball._westiePushed=true;
  ball.phase="roll";ball.rollT=0;ball.life=Math.max(ball.life,.85);
  ball.mesh.position.y=BALL_FLOOR_PHYSICS.y;
  ball.vel.set(dx*2.05,0,dz*2.05);
  return true;
}
function resolveFloorBounce(ball){
  const impactSpeed=Math.max(0,-ball.vel.y),bounceNumber=(Number(ball.bounces)||0)+1;
  const index=Math.min(bounceNumber-1,BALL_FLOOR_PHYSICS.restitution.length-1);
  const reboundSpeed=Math.min(BALL_FLOOR_PHYSICS.maxReboundSpeed,impactSpeed*BALL_FLOOR_PHYSICS.restitution[index]);
  const horizontal=BALL_FLOOR_PHYSICS.horizontalRetention[index];
  ball.bounces=bounceNumber;ball.vel.x*=horizontal;ball.vel.z*=horizontal;
  if(bounceNumber>BALL_FLOOR_PHYSICS.maxBounces||reboundSpeed<BALL_FLOOR_PHYSICS.minReboundSpeed){
    ball.vel.y=0;ball.phase="roll";ball.rollT=0;return false;
  }
  ball.vel.y=reboundSpeed;
  if(bounceNumber===1)ball.life=Math.max(Number(ball.life)||0,2.55);
  return true;
}
function battleShot(){
  const sp=BATTLE_SPOTS[G.battleSpot||0];
  return {rack:sp.rack,deep:sp.deep,super:sp.super,money:false,val:sp.val,ball:G.shotIdx%5,label:sp.n,p:sp.p,battle:true,spotIdx:G.battleSpot||0,
    superChanceId:sp.super?(G.battleChargeSuperChanceId||G.superChanceId||0):0};
}
function curShot(){return G.mode==="panoramic"?(typeof panoramicShot==="function"?panoramicShot():null):(G.mode==="battle"?battleShot():(G.mode==="rackrush"?rackRushShot():G.seq[G.shotIdx]));}
function shotBase(shot){
  if(!shot)return RACKS[2].p;
  if(shot.super)return HALFCOURT.p;
  if(shot.deep!=null)return DEEPS[shot.deep].p;
  if(shot.p)return shot.p;
  return RACKS[shot.rack].p;
}
function shotMat(shot){
  if(!shot)return matBall;
  /* 10 分球用本次机会随机到的颜色;深远球仍是原来的绿色。
     原来两者共用 matDeep,10 分球在画面上和普通深远球分不开。 */
  if(shot.super){
    const mats=window.AIBA.runtime.service("rendering:materials");
    return mats&&mats.superBallMaterial?mats.superBallMaterial(G.superSkin||0):matDeep;
  }
  return shot.deep!=null?matDeep:(shot.money?matGold:matBall);
}
window.AIBARuntimeSupplyMaterial=money=>money?matGold:matBall;
function shotIdeal(shot){
  if(shot&&shot.super)return IDEAL_HALF;
  return shot&&shot.deep!=null?IDEAL_DEEP:IDEAL;
}
function isSameShotSpot(a,b){
  if(!a||!b)return false;
  const pa=shotBase(a),pb=shotBase(b);
  return pa.distanceTo(pb)<0.05;
}
function buildSeq(money){
  const s=[];
  for(let r=0;r<5;r++){
    for(let b=0;b<5;b++){
      const m=(r===money)||b===4;
      s.push({rack:r,ball:b,val:m?2:1,money:m,deep:null});
    }
    if(r===1)s.push({deep:0,val:3,money:false,rack:null});
    if(r===2)s.push({deep:1,val:3,money:false,rack:null});
  }
  return s;
}
function setHandBall(){
  const s=curShot();
  if(!s){handBall.visible=false;pBall.visible=false;return;}
  const m=shotMat(s);
  handBall.material=m;pBall.material=m;
  handBall.visible=true;pBall.visible=true;
}
function updPowerUI(){
  const s=curShot();const isDeep=s&&(s.deep!=null||s.super);
  const hide=barHiddenFor(s);
  $("powerWrap").style.display="none";
  if(hide){
    hidePlayerPowerUI();
    if(!G.blindToasted){
      G.blindToasted=true;
      const darkForest=!!globalThis.AIBARainforest?.isPitchDarkBlind?.();
      toast(darkForest?"🌑 森林陷入漆黑 · 投篮条消失了…":(G.diff==="easy"?"新秀挑战升级 · 最后30%隐藏投篮条":(G.mode==="battle"?"前5球热手结束 · 蓄力条隐藏,靠手感出手":(G.mode==="rackrush"?"本关进入手感投篮 · 蓄力条隐藏":"盲投模式!投篮条已隐藏 · 凭手感节奏出手"))),darkForest?"#c792ff":"#ffd23f");
    }
    return;
  }
  const ideal=weatherAdjustedIdeal(s,false), zone=playerSweetZone();
  const z=$("pZone"),sw=$("pSweet");
  z.style.bottom=(ideal-zone)+"%";z.style.height=(zone*2)+"%";
  sw.style.bottom=(ideal-zone*0.5)+"%";sw.style.height=zone+"%";
  const powerLabel=s&&s.super?"中场10分 力量↑":(G.mode==="battle"&&s&&s.deep!=null?"彩球5分 力量↑":(isDeep?"深远球 力量↑":"甜区"));
  $("pTag").textContent=currentWeather==="rain"?"雨天加力 · "+powerLabel:powerLabel;
  $("pTag").style.bottom=(ideal-2)+"%";
}
function updDotsUI(){
  const s=curShot(),wrap=$("hudDots");
  if(!s){wrap.innerHTML="";$("hudRackName").textContent="完成!";return;}
  if(G.mode==="panoramic"){
    wrap.innerHTML="";
    return;
  }
  if(G.mode==="battle"){
    const sp=BATTLE_SPOTS[G.battleSpot||0];
    const st=battleSpotStatus(G.battleSpot||0);
    $("hudRackName").textContent=(sp.super?"🔥 ":"🎯 ")+sp.n+" ("+sp.val+"分 · "+st.label+")";
    wrap.innerHTML=BATTLE_SPOTS.map((p,i)=>{
      const sst=battleSpotStatus(i);
      return '<i class="'+(i===G.battleSpot?"gold ":"")+(p.super?"deep":"")+(sst.ok?"":" used")+'"></i>';
    }).join("");
    updBattleUI();
    return;
  }
  if(G.mode==="rackrush"){
    const rush=G.rush,pos=(rush?rush.shotNo:0)%5,next=pos+1;
    if(isRackRushSpeed(rush))$("hudRackName").textContent=next===5?"彩球到位 · 命中4分":"百分竞速 · 下一球3分";
    else $("hudRackName").textContent=(next===5?"花球到位 · 命中3分":"连续供球 · 下一球2分")+(G.timer<=10?" + FINAL BONUS":"");
    let h="";for(let b=0;b<5;b++)h+='<i class="'+(b===4?"gold":"")+(b<pos?" used":"")+'"></i>';
    wrap.innerHTML=h;return;
  }
  if(s.deep!=null){
    $("hudRackName").textContent="⚡ MINE-DEW 深远三分 (3分)";
    wrap.innerHTML='<i class="deep"></i>';return;
  }
  $("hudRackName").textContent=RACKS[s.rack].n+(s.rack===G.moneyRack?" 💰全花球架":"");
  let h="";
  for(let b=0;b<5;b++){
    const gold=(s.rack===G.moneyRack)||b===4;
    h+='<i class="'+(gold?"gold":"")+(b<s.ball?" used":"")+'"></i>';
  }
  wrap.innerHTML=h;
}
// G.seq is replaced at the start of every run, including battle and rack rush.
let overchargeRun=null,overchargeCount=0,cosmicBall=null;
function cosmicViewEnd(b){
  return b.groundImpact?b.groundImpact.t+2.55:b.scoreT+.18;
}
const COSMIC_FINAL_FALL_LEAD=.095;
function cosmicFlightStep(age,dt,impact){
  if(!impact)return dt;
  // Spend a few extra screen frames on the last metres through the net.
  // Split at both boundaries so coarse frames never skip the slow section.
  const slowStart=AIBABallPhysics.COSMIC_DROP_T-COSMIC_FINAL_FALL_LEAD;
  const fullSpeed=Math.min(dt,Math.max(0,slowStart-age));
  const slowSpan=Math.max(0,impact.t-(age+fullSpeed));
  const slowTime=Math.min(dt-fullSpeed,slowSpan/.21);
  return dt-slowTime*(1-.21);
}
function cosmicShotInFlight(){
  return cosmicBall&&cosmicBall.t<cosmicViewEnd(cosmicBall)&&balls.includes(cosmicBall);
}
function startCharge(){
  if(cosmicShotInFlight())return false;
  if(!G.canShoot||G.charging||G.moving||G.cutAway||G.battleCut)return false;
  if(G.mode==="battle"&&!battleSpotAvailable(G.battleSpot)){
    if(!battleAutoMoveIfNeeded())toast(battleSpotStatus(G.battleSpot).label,"#9fd1ff");
    return false;
  }
  if(currentScenePreset==="christmasEve"&&window.AIBAChristmasWestie?.blocksPractice())return false;
  if(hero.on&&hero.mode==="speed")endHero();
  G.chargeWetness=meadowBallWetness();
  G.charging=true;G.power=0;G.apexed=false;
  const chargeShot=curShot();
  /* 这一球的姿势微扰用“模式 + 球序”作 key：同一个 ?seed 的重试/回放保持一致，
     不把 Math.random 的演出噪声混进用户调好的 T台关键帧。 */
  const poseKey=G.mode==="battle"?1000+(G.battleSpot||0):
    G.mode==="rackrush"?2000+((G.rush&&G.rush.shotNo)||G.shotIdx):G.shotIdx;
  G.shotPoseNoiseKey=Number(poseKey)||0;
  G.battleChargeSuperChanceId=G.mode==="battle"&&chargeShot&&chargeShot.super?(G.superChanceId||0):0;
  if(Math.random()<0.35)shoeSqueak(true);
  if(!G.practice&&G.seq&&G.shotIdx===G.seq.length-1&&G.mode==="contest")playAudioEvent("final_shot");else if(Math.random()<0.28)playerEffort("load");
  return true;
}
function doRelease(automatic=false){
  if(!G.charging){VISION.ownsCharge=false;return;}
  VISION.ownsCharge=false;
  G.charging=false;
  if(navigator.vibrate)navigator.vibrate(6);
  const power=G.power;$("pFill").style.height="0%";
  hidePlayerPowerUI();
  const shot=curShot(); if(!shot){return;}
  releaseShot(power,shot,automatic);
}
function afterPlayerLands(delay,callback){
  const started=performance.now(),minimum=Math.max(0,delay||0),sequence=G.seq;
  let wasAirborne=!!(globalThis.AIBAShotPhysics&&AIBAShotPhysics.isAirborne());
  const wait=()=>{
    if(sequence!==G.seq||G.buzzed)return;
    const elapsed=performance.now()-started;
    const airborne=globalThis.AIBAShotPhysics&&AIBAShotPhysics.isAirborne();
    if(airborne)wasAirborne=true;
    if(elapsed>=minimum&&!airborne&&!window.AIBAShotMotion?.waitingForBalance()){if(wasAirborne)window.playerReaction?.("land");callback();return;}
    setTimeout(wait,32);
  };
  setTimeout(wait,minimum);
}
/* ---------------- 真实物理出手（PH-2，?physics=real） ----------------
   开关：默认真实物理（PH-5）；URL ?physics=classic / ?physics=real 会记进 localStorage，之后不带参数也沿用。
   全部模式都接（PH-4）：绝杀的封盖 / 干扰 / 犯规改判走 forcePhysicsOutcome / resimPhysicsBall。 */
const PHYSICS_PREF_KEY="aiba-physics-mode";
let physicsModePref=null;
/* PH-5：默认真实物理。?physics=classic 切回旧"掷骰子"判定并记在本机（回滚通道保留一个版本周期）。 */
function physicsModeRequested(){
  if(physicsModePref!==null)return physicsModePref;
  let mode="real";
  try{
    const q=new URLSearchParams(location.search).get("physics");
    if(q==="real"||q==="classic"){mode=q;localStorage.setItem(PHYSICS_PREF_KEY,q);}
    else if(localStorage.getItem(PHYSICS_PREF_KEY)==="classic")mode="classic";
  }catch(e){}
  physicsModePref=mode==="real";
  return physicsModePref;
}
function physicsShotsOn(){
  return !!(globalThis.AIBABallPhysics&&physicsModeRequested());
}
/* 篮筐手感档：?rim=firm（真实比赛弹性）/ ?rim=soft（默认，街机常用的"友好筐"）。
   两档都由 ball-physics.js 的 equalize 自动配平，期望命中率不变，变的是"磕筐后的样子"。 */
let rimTuningPref=null;
function physicsTuning(){
  if(rimTuningPref===null){
    let rim="soft";
    try{const q=new URLSearchParams(location.search).get("rim");if(q==="firm"||q==="soft")rim=q;}catch(e){}
    rimTuningPref=globalThis.AIBABallPhysics.TUNING_PRESETS[rim]||null;
  }
  return rimTuningPref;
}
function physicsColliders(){
  const PHYS=globalThis.AIBABallPhysics;
  return currentScenePreset==="indoor"?PHYS.INDOOR_COLLIDERS:null;
}
/* 可复现随机源（?seed=N）里取一个标准正态数：出手差异 */
function aibaGauss(){
  const a=Math.max(1e-9,aibaRoll()),b=aibaRoll();
  return Math.sqrt(-2*Math.log(a))*Math.cos(2*Math.PI*b);
}
/* 把一次模拟结果装到球上。t0 = 这条轨迹在球自己的时间轴上从哪一刻开始
   （出手时为 0；空中撞球、绝杀改判后重新模拟时是当时的 b.t）。 */
function applyPhysicsResult(b,res,t0){
  const PHYS=globalThis.AIBABallPhysics,start=Number(t0)||0;
  /* tf 沿用旧语义"球到篮筐的时刻"：回放取景、英雄时刻都按它卡点 */
  const arrive=res.events.find(e=>e.type==="rim"||e.type==="board"||e.type==="connector"||e.type==="net"||e.type==="made"||e.type==="decided");
  b.phase="path";b.physics=true;
  b.path=res.path;b.events=res.events;b.evi=0;b.pathT0=start;b.endT=start+res.endT;
  b.willMake=res.made;b.physicsKind=res.kind;b.outcome=PHYS.legacyOutcome(res);
  b.tf=start+(arrive?arrive.t:res.decidedT);
  b.scoreT=start+(res.made?res.madeT:(arrive?arrive.t:res.decidedT));
  if(b.cosmic){
    const floor=res.events.find(e=>e.type==="floor"&&start+e.t>=b.scoreT);
    b.groundImpact=floor?{x:floor.x,z:floor.z,t:start+floor.t}:null;
    if(floor)b.endT=Math.max(b.endT,cosmicViewEnd(b)+.08);
  }
  b.decidedAt=start+res.decidedT;
  return b;
}
/* 模拟用的确定性出手点：站位（取整到厘米）+ 朝篮筐前移 .32m + 按身高换算的出手高度。
   不能用手的实际位置：手随动画时序差几厘米，压在命中边界上的球就会同种子不同结果
   （rng-determinism 实测第 2、5 球翻转）；对手按结果找轨迹时尝试次数也会变，
   随机数消耗量跟着变，后面所有随机结果都被带偏。画面仍从手里出球，见 visualOffset。 */
function canonicalRelease(pos,star){
  const cfg=window.AIBA_CONFIG,body=cfg&&cfg.bodyProfileFor?cfg.bodyProfileFor(star):null;
  const h=body&&Number(body.h)||1;
  const x=Math.round(pos.x*100)/100,z=Math.round(pos.z*100)/100;
  const dx=HOOP.x-x,dz=HOOP.z-z,d=Math.hypot(dx,dz)||1;
  return new THREE.Vector3(x+dx/d*.32,Math.round(2.6*h*100)/100,z+dz/d*.32);
}
function newPhysicsBall(p0,L,res,material,fields){
  const mesh=new THREE.Mesh(ballGeo,material);
  mesh.castShadow=true;mesh.position.copy(p0);
  AIBAChristmasCourt.displayBall(mesh);scene.add(mesh);
  const blob=new THREE.Mesh(blobGeo,blobMat.clone());
  blob.rotation.x=-Math.PI/2;blob.position.set(p0.x,0.02,p0.z);scene.add(blob);
  const b=Object.assign({mesh,blob,p0:p0.clone(),v0:new THREE.Vector3(L.v[0],L.v[1],L.v[2]),t:0,
    vel:new THREE.Vector3(),made:false,life:3,bounces:0,rec:[],timeLeft:0,hot:false,dramaticMiss:false,
    postNetRetention:.2,backspin:1,sideSpin:0,netDir:0,startPos:p0.clone(),launchTf:L.tf,launchU:L.u,launchDepth:L.depth},fields||{});
  /* 模拟从确定性出手点出发，画面从手出发：前 .18s 把两者的差平滑收掉 */
  b.simP0=new THREE.Vector3(L.p[0],L.p[1],L.p[2]);
  b.visualOffset=p0.clone().sub(b.simP0);
  return applyPhysicsResult(b,res,0);
}
function physicsLaunchOpts(extra){
  const PHYS=globalThis.AIBABallPhysics;
  return Object.assign({map:PHYS.DIFF_MAPS[G.diff]||PHYS.DEFAULT_MAP,tuning:physicsTuning(),colliders:physicsColliders(),venue:currentScenePreset},extra||{});
}
/* 按既有判定（进 / 不进）找一条真实轨迹：对手、AI 表演、绝杀防守改判用。 */
function physicsBallForOutcome(p0,simP0,tf,want,rng,material,fields,extra){
  const PHYS=globalThis.AIBABallPhysics,sp=simP0||p0;
  const out=PHYS.launchForOutcome([sp.x,sp.y,sp.z],physicsLaunchOpts(Object.assign({tf,want,rng},extra||{})));
  out.launch.tf=tf;out.launch.u=out.u;
  return newPhysicsBall(p0,out.launch,out.res,material,fields);
}
/* 已经在飞的物理球改判（绝杀防守）：从出手点重新找一条结果为 want 的轨迹 */
function forcePhysicsOutcome(b,want,uCenter){
  const PHYS=globalThis.AIBABallPhysics;if(!b||!b.physics)return false;
  const sp=b.simP0||b.p0;
  const out=PHYS.launchForOutcome([sp.x,sp.y,sp.z],physicsLaunchOpts({tf:b.launchTf,want,rng:aibaRoll,uCenter}));
  b.v0.set(out.launch.v[0],out.launch.v[1],out.launch.v[2]);b.launchU=out.u;
  applyPhysicsResult(b,out.res,0);
  return true;
}
/* 从指定状态重新模拟（封盖、空中撞球）：球真实地被打飞，结果由物理决定 */
function resimPhysicsBall(b,p,v,w,t0){
  const PHYS=globalThis.AIBABallPhysics;if(!b||!b.physics)return false;
  const tuning=physicsTuning();
  const res=PHYS.simulate({p,v,w:w||[0,0,0]},{tuning,colliders:physicsColliders(),venue:currentScenePreset});
  applyPhysicsResult(b,res,t0);
  return res;
}
function spawnPhysicsBall(shot,err,latErr,zone,isDeep,faceAim,faceYawRad,power,ideal,cosmic){
  const PHYS=globalThis.AIBABallPhysics;
  const p0=new THREE.Vector3();ballWorldPos(p0,true);
  handBall.visible=false;pBall.visible=false;
  const sim=canonicalRelease(P.pos,G.myStar);
  const dist=Math.hypot(HOOP.x-sim.x,HOOP.z-sim.z);
  const tf0=shotFlightTime(0.78+dist*0.062,G.myStar,shot);
  const u=err/Math.max(.5,zone);
  const pWind=globalThis.AIBARainforest?.phantomWindForShot?.(sim,HOOP);
  const lOpts=physicsLaunchOpts({tf:tf0,u,power,ideal,lat:latErr,noise:aibaGauss(),luck:aibaRoll(),wind:pWind?.active?pWind.wind:null});
  const latM=(lOpts.map&&lOpts.map.latMeters)||0.9;
  // ball-physics.js 里 +ang 往 +X(右)偏，而视觉/相机/player.rotation.y 里 +yawRad 往 -X(左)转，故取反并按弧度换算
  if(faceYawRad)lOpts.lat=(latErr-(faceAim||0))-(faceYawRad*dist)/latM;
  const L=PHYS.launch([sim.x,sim.y,sim.z],lOpts);
  const res=cosmic?PHYS.cosmicFlight(L.p,lOpts):PHYS.simulate(L,lOpts);
  L.tf=tf0;L.u=u;
  return newPhysicsBall(p0,L,res,shotMat(shot),{
    val:shot.val,baseVal:shot.baseVal||shot.val,bonus:shot.bonus||0,money:shot.money,deep:isDeep,super:!!shot.super,rush:G.mode==="rackrush",
    timeLeft:G.timer,cosmic,hot:G.streak>=3,perfect:Math.abs(u)<=.5,lateralError:latErr,netDir:clamp(latErr*.9/.3,-1,1),
    shooterPos:P.pos.clone(),shooterFace:P.face,poseNoiseKey:G.shotPoseNoiseKey,superChanceId:shot.superChanceId||0});
}
function releaseShot(power,shot,automatic=false,meterPower=power){
  const isBattle=G.mode==="battle";
  const isRush=G.mode==="rackrush";
  const isDeep=shot.deep!=null||shot.super;
  const ideal=weatherAdjustedIdeal(shot,true);
  const zone=playerSweetZone();
  /* r 决定这一球是 swish / rattle / bank / miss —— 全游戏最关键的一次随机,
     走可复现通道(?seed=N 固定)。演出用的随机不动。 */
  const err=power-ideal, a=Math.abs(err), r=aibaRoll();
  // lateral error = device tilt + vision face aim (when visionAim mode active) + hand noise
  const aimDist=Math.max(.5,Math.hypot(HOOP.x-P.pos.x,HOOP.z-P.pos.z));
  const faceAim=(window.AIBAVisionAim&&typeof window.AIBAVisionAim.shotLat==="function")?window.AIBAVisionAim.shotLat(aimDist):0;
  const faceYawRad=(window.AIBAVisionAim&&typeof window.AIBAVisionAim.yawRad==="function")?window.AIBAVisionAim.yawRad():0;
  const tl=tiltDeg()*DIFFS[G.diff].latK+faceAim;
  const latErr=tl+aibaRollRange(-0.035,0.035);   // 手抖也影响结果,一并可复现
  const al=Math.abs(latErr);
  let outcome;
  if(a<=zone*0.5)outcome="swish";
  else if(a>zone*1.8)outcome="miss";
  else{
    /* 原来这里是两行嵌套三元,读不出一件要紧的事:**救回路径只有过蓄有**。
       `err>0 && r<...` 才走 bank(球太冲、打板落下);欠蓄一律落到 rimout。
       而新手天然更容易欠蓄 —— 等于系统性地惩罚新手。
       这里给欠蓄补一条物理上说得通的路:球短了磕前框、涮一下滚进去(rattle)。
       概率按难度给(config.js 的 underSave):新秀 .22、全明星 .10、名人堂 0 ——
       所以名人堂的判定和改之前**逐位相同**。
       注意不是"欠蓄必进":它只把一部分 rimout 变成 rattle,不动 swish 那条线。 */
    const near=a<=zone;                                   // 甜区边缘 vs 更外圈
    const pRattle=near?0.5:0.15;                          // 涮筐进
    const pRattleOut=near?0.7:0.4;                        // 涮出去
    const saveChance=err>0?0.15:(DIFFS[G.diff]&&DIFFS[G.diff].underSave||0);
    const pSave=pRattleOut+saveChance;
    if(r<pRattle)outcome="rattle";
    else if(r<pRattleOut)outcome="rattleout";
    else if(r<pSave)outcome=err>0?"bank":"rattle";
    else outcome="rimout";
  }
  // tilt drags the ball sideways and downgrades the result
  if(outcome!=="miss"){
    if(al>0.3)outcome="miss";
    else if(al>0.2&&outcome!=="rimout")outcome="rimout";
    else if(al>0.12&&outcome==="swish")outcome=r<0.5?"rattle":"rattleout";
    else if(al>0.12&&outcome==="bank")outcome="rattleout";
  }
  /* 大横向误差仍然是失手，但不再把球发到篮筐旁边很远的冷冰冰 miss。
     把它落到篮筐外缘，给玩家一个可读的擦框/砸框反馈，结果仍然严格算 miss。 */
  const dramaticMiss=outcome==="miss"&&al>.3;
  // hide rack ball in contest mode; battle mode has infinite balls at each spot.
  /* 常规架上的球现在是**拿球那一刻**就从架上消失的(motion.js 的 rackPickupSource),
     这里再摘一次就是重复处理 —— 会把已经滚到新槽位的另一颗球误当成本次这颗藏掉。
     深远球没有架子、仍然是"出手即消失"。 */
  if(!isBattle&&!isRush&&shot.deep!=null)deepBalls[shot.deep].visible=false;
  /* 真实物理（?physics=real）：上面的 outcome 只是旧判定的参考值，不再生效——
     误差映射成出手速度，结果交给 ball-physics.js 的碰撞模拟。 */
  if(overchargeRun!==G.seq){overchargeRun=G.seq;overchargeCount=0;}
  const pWindPeek=globalThis.AIBARainforest?.phantomWindForShot?.(P.pos,HOOP);
  const downwardGhostWind=!!(pWindPeek?.active&&pWindPeek.wy<-0.15);
  const overcharged=!automatic&&!downwardGhostWind&&meterPower>playerPowerSweetBand().end;
  overchargeCount=overcharged?overchargeCount+1:0;
  const cosmic=overchargeCount===5;
  if(cosmic){overchargeCount=0;toast("宇宙弧线","#a9dfff");}
  else if(overcharged)toast("蛮力投篮 "+overchargeCount+"/5","#ffc570");
  // Even the classic rules use collision resolution for extreme player releases:
  // after a board contact it must still be possible to score.
  const extreme=power<ideal*.55||(err>zone&&err>(100-ideal)*.7);
  if(physicsShotsOn()||((extreme||cosmic)&&globalThis.AIBABallPhysics)){
    const ball=spawnPhysicsBall(shot,err,latErr,zone,isDeep,faceAim,faceYawRad,power,ideal,cosmic);
    if(cosmic)cosmicBall=ball;
    return afterBallSpawn(ball,shot,err,isBattle,isRush,isDeep);
  }
  // spawn from the hands (any camera mode)
  const p0=new THREE.Vector3();ballWorldPos(p0,true);
  handBall.visible=false;pBall.visible=false;
  const dirH=HOOP.clone().sub(p0);dirH.y=0;const dist=dirH.length();dirH.normalize();
  const perp=V3(dirH.z,0,-dirH.x);
  let depth=0,lat=0;
  if(outcome==="swish"){depth=rnd(-0.03,0.03);lat=clamp(latErr*0.5,-0.06,0.06)+rnd(-0.02,0.02);}
  else if(outcome==="rattle"||outcome==="rattleout"){depth=0.17*Math.sign(err||1);lat=clamp(latErr,-0.12,0.12)+rnd(-0.05,0.05);}
  else if(outcome==="bank"){depth=0.55;lat=clamp(latErr*0.5,-0.1,0.1);}
  else if(outcome==="rimout"){depth=0.27*Math.sign(err||1);lat=clamp(latErr*1.2,-Math.max(.08,SHOT_RIM_RADIUS-SHOT_BALL_RADIUS*.58),Math.max(.08,SHOT_RIM_RADIUS-SHOT_BALL_RADIUS*.58))+rnd(-0.07,0.07);}
  else if(dramaticMiss){depth=0.16*Math.sign(err||1);lat=Math.abs(faceAim)>0.35?(latErr+rnd(-.08,.08)):(clamp(latErr*1.12,-.42,.42)+rnd(-.05,.05));}
  else{depth=err>0?0.58:clamp(err*0.055,-1.5,-0.55);lat=Math.abs(faceAim)>0.35?(latErr+rnd(-.1,.1)):(clamp(latErr*2,-0.9,0.9)+rnd(-0.2,0.2));}
  let T;
  if(outcome==="bank")T=V3(clamp(lat*4,-0.55,0.55)+rnd(-0.08,0.08),3.45+rnd(0,0.25),-8.42);
  else T=HOOP.clone().addScaledVector(dirH,depth).addScaledVector(perp,lat);
  const tf=shotFlightTime(0.78+dist*0.062,G.myStar,shot);
  const v0=V3((T.x-p0.x)/tf,(T.y-p0.y)/tf+4.9*tf,(T.z-p0.z)/tf);
  const mesh=new THREE.Mesh(ballGeo,shotMat(shot));
  mesh.castShadow=true;   // 飞行中的球在地板上扫过一道影子,是很便宜的一条运动线索
  mesh.position.copy(p0);AIBAChristmasCourt.displayBall(mesh);scene.add(mesh);
  const blob=new THREE.Mesh(blobGeo,blobMat.clone());
  blob.rotation.x=-Math.PI/2;blob.position.set(p0.x,0.02,p0.z);scene.add(blob);
  const hot=G.streak>=3;
  /* 火焰轨迹只奖励"这一球投得准",不奖励"最近手感好" ——
     所以门槛是出手误差落在甜区内圈(和 outcome==="swish" 同一条线),
     而不是连中数。连中只决定火烧得多旺(hot-hand.js 里按档加粒子)。
     换句话说:完美出手才点火,热手让火更粗。 */
  const perfect=a<=zone*0.5;
  const postNetRetention=clamp(.17+dist*.004+(isDeep?.04:0)+(perfect?.025:0),.17,.27);
  const backspin=clamp(.68+(perfect?.42:0)+(isDeep?.10:0)+(err<0?.10:0),.48,1.65);
  const sideSpin=clamp(latErr*1.8,-.85,.85);
  const B={mesh,blob,p0:p0.clone(),v0,tf,t:0,phase:"fly",outcome,vel:new THREE.Vector3(),
    val:shot.val,baseVal:shot.baseVal||shot.val,bonus:shot.bonus||0,money:shot.money,deep:isDeep,super:!!shot.super,rush:isRush,made:false,life:3,bounces:0,
    rec:[],timeLeft:G.timer,hot,perfect,dramaticMiss,lateralError:latErr,postNetRetention,backspin,sideSpin,netDir:clamp(lat/.42,-1,1),
    startPos:p0.clone(),shooterPos:P.pos.clone(),shooterFace:P.face,poseNoiseKey:G.shotPoseNoiseKey,
    superChanceId:shot.superChanceId||0};
  return afterBallSpawn(B,shot,err,isBattle,isRush,isDeep);
}
/* 球已生成之后的回合推进：统计、下一球、英雄时刻。旧判定与真实物理共用。 */
function afterBallSpawn(B,shot,err,isBattle,isRush,isDeep){
  B.resultClutch=noteResultAttempt(shot);balls.push(B);
  ballHandSound("release");
  if(isDeep||Math.random()<.48)playerEffort(isDeep?"deep":"release");
  if(Math.random()<.30)window.playerReaction?.("pant");
  const phSt=globalThis.AIBARainforest?.phantomState?.();
  if(phSt&&phSt.active&&!B.opp&&!B.silent&&!B.cosmic&&Math.random()<0.5){
    B._gengarBlockArmed=true;
    B._gengarBlockPose=["kick","headbutt","belly","slap"][Math.floor(Math.random()*4)];
  }
  G.lastErr=err;
  // stats
  if(!G.practice&&!isBattle&&!isRush&&G.mode!=="panoramic"){
    if(isDeep)G.stats.deepT++;
    if(shot.money)G.stats.moneyT++;
  }
  if(G.mode==="panoramic"){
    if(window.AIBAPanoramic&&AIBAPanoramic.onShotReleased)AIBAPanoramic.onShotReleased();
    G.shotIdx++;G.canShoot=false;
    afterPlayerLands(220,()=>{
      window.AIBAPanoramic?.queueNextBall();
    });
    return;
  }
  if(isBattle){
    if(shot.super)G.stats.deepT++;
    battleUseSpot(shot.spotIdx);
    G.battleChargeSuperChanceId=0;
    G.shotIdx++;G.canShoot=false;
    afterPlayerLands(260,()=>{
      if(G.state!=="battle"||G.battleOver)return;
      if(!battleAutoMoveIfNeeded())readyBall();
    });
    return;
  }
  if(isRush){
    const rush=G.rush;if(!rush)return;
    B.rushRunId=rush.id;
    rush.attempts++;rush.levelAttempts++;rush.shotNo++;G.shotIdx++;G.canShoot=false;
    const cfg=RACK_RUSH_LEVELS[rush.level],expectedCharge=shotIdeal(shot)/Math.max(1,playerChargeRate());
    const speedFeed=G.diff==="easy"?1.16:(G.diff==="hard"?.96:1.06);
    const feed=isRackRushSpeed(rush)?speedFeed:cfg.feed;
    if(rush.supply)rush.supply.readyIn=Math.max(.06,feed-expectedCharge-RACK_PICKUP_SECONDS);
    if(!B.cosmic)window.AIBAHeroMoments?.onRackRushBallSpawn(B);
    return;
  }
  // hero moment: last ball / buzzer beater / tiebreak
  const isLast=G.shotIdx===G.seq.length-1;
  /* 每日绝杀模式的核心是第一人称看球和全场反应,不切英雄时刻特写。 */
  if(!B.cosmic&&G.mode!=="lastshot"&&!G.practice&&(isLast||G.buzzed)&&heroPredictedMake(B))startHero(B);
  // advance
  G.shotIdx++;G.canShoot=false;
  const nxt=curShot();if(nxt){if(G.mode==="contest"&&shot&&nxt.rack!==shot.rack&&shot.rack!==null){if(nxt.rack===G.moneyRack)playAudioEvent("contest_moneyrack");else if(nxt.rack===4)playAudioEvent("contest_finalrack");}const samePos=isSameShotSpot(nxt,shot);afterPlayerLands(samePos?260:200,()=>{if(G.state!=="round"&&G.state!=="tiebreak")return;if(samePos){readyBall();}else{walkTo(nxt,readyBall,{overlapPass:true});}});}
}
function readyBall(walkInfo){
  if(G.buzzed)return;
  if(G.mode==="battle"&&G.battleOver)return;
  if(!curShot())return;
  cosmicGroundFX.prime(currentScenePreset);
  if(G.mode==="battle"&&!battleSpotAvailable(G.battleSpot)){
    if(battleAutoMoveIfNeeded())return;
  }
  handBall.visible=false;pBall.visible=false;
  updDotsUI();
  startPass(walkInfo&&walkInfo.target,walkInfo&&walkInfo.face);
}
function playRimImpactSound(b,made){
  if(!b||b.rimSoundPlayed)return false;
  b.rimSoundPlayed=true;
  // 旧系统的球没有碰撞冲量，给一个中等值，让篮筐也颤一下
  if(globalThis.AIBAHoopDynamics&&b.mesh)AIBAHoopDynamics.impact("rim",{x:b.mesh.position.x,y:b.mesh.position.y,z:b.mesh.position.z,impulse:2.6});
  impactSfx(made?"rimMake":"rim",2.6,b.mesh?.position);
  document.documentElement.dataset.lastRimSound=made?"make":"miss";
  return true;
}
function madeShotSound(b){
  const ev=b&&b._madeEvent;
  const rimHits=ev&&Number.isFinite(ev.rimHits)?ev.rimHits:(b&&b.outcome==="rattle"?2:0);
  const boardHits=ev&&Number.isFinite(ev.boardHits)?ev.boardHits:(b&&b.outcome==="bank"?1:0);
  const speed=ev&&Number.isFinite(ev.speed)?ev.speed:(b&&b.v0?Math.min(9,Math.max(2.5,Math.hypot(b.v0.x||0,b.v0.z||0,3.8))):4.6);
  const offset=ev&&Number.isFinite(ev.offset)?ev.offset:(boardHits?0.35:0.15);
  // 真实物理逻辑：只有空心或高速擦板入网才触发爽脆刷网声；砸框多下慢悠悠掉进网只触发极轻的尼龙网擦声
  let netStyle="swish";
  if(rimHits>=2||(rimHits>=1&&speed<3.6))netStyle="brush";
  else if(rimHits===1)netStyle="softSwish";
  else if(boardHits>0)netStyle="bankSwish";
  sSwish({speed,offset,rimHits,boardHits,netStyle});
}
function madeBall(b){
  b.made=true;
  if(!b.opp&&!b.silent){
    globalThis.AIBAWorldWonders?.lunarCelebrate(b.cosmic===true);
    globalThis.AIBARainforest?.onShotResult?.(true);
  }
  triggerStreetCrowdReaction("make",b.val);
  if(G.mode==="panoramic"){
    if(window.AIBAPanoramic&&AIBAPanoramic.onShotResult)AIBAPanoramic.onShotResult(true);
    bloomOnScore(b.val);pulseNet(1,b.netDir);madeShotSound(b);
    const big=G.streak>=4;
    cheerSound(big);G.cheer=Math.min(1,G.cheer+(big?.75:.45));
    if(navigator.vibrate)navigator.vibrate(big?[16,24,16]:16);
    popScore("✔ 命中","#7CFC6B");
    toast(CHEERS[(Math.random()*CHEERS.length)|0]+(G.streak>=3?" 🔥x"+G.streak:""),big?"#ffd23f":"#7CFC6B");
    return;
  }
  if(G.practice){
    pulseNet(1,b.netDir);madeShotSound(b);cheerSound(false);G.cheer=Math.min(1,G.cheer+0.4);
    if(navigator.vibrate)navigator.vibrate(18);
    popScore("✔ 命中","#7CFC6B");toast(CHEERS[(Math.random()*CHEERS.length)|0]);
    return;
  }
  noteResultMake(b);if(G.mode==="rackrush"){
    if(!G.rush||G.state!=="rackrush")return;
    const rush=G.rush,cfg=RACK_RUSH_LEVELS[rush.level],target=isRackRushSpeed(rush)?RACK_RUSH_SPEED_TARGET:rackRushTarget(rush.level);
    const prevTotal=rush.total;rush.levelScore+=b.val;rush.total+=b.val;rush.makes++;rush.levelMakes++;if(isRackRushSpeed(rush)){if(prevTotal<25&&rush.total>=25)playAudioEvent("speed100_25");else if(prevTotal<50&&rush.total>=50)playAudioEvent("speed100_50");else if(prevTotal<75&&rush.total>=75)playAudioEvent("speed100_75");else if(prevTotal<90&&rush.total>=90)playAudioEvent("speed100_90");}G.score=rush.total;G.streak++;G.missRun=0;rush.bestStreak=Math.max(rush.bestStreak,G.streak);
    bloomOnScore(b.val);pulseNet(1,b.netDir);madeShotSound(b);
    const big=b.money||b.bonus||G.streak>=5;
    cheerSound(big);G.cheer=Math.min(1,G.cheer+(big ? .8 : .45));
    if(navigator.vibrate)navigator.vibrate(big?[16,24,16]:12);
    const label="+"+b.val+(b.bonus?" FINAL":"");
    popScore(label,b.bonus?"#ff5d4d":(b.money?"#ffd23f":"#7CFC6B"));
    const ending=isRackRushSpeed(rush)&&rush.total>=RACK_RUSH_SPEED_TARGET;
    if(ending)beginFinalAudioWindow();
    const momentumSpoke=!ending&&triggerMakeRunVoice();
    if(big&&!momentumSpoke)toast((b.money?"花球! ":"")+(b.bonus?"最后10秒加成 · ":"")+CHEERS[(Math.random()*CHEERS.length)|0],b.bonus?"#ff8d7a":"#ffd23f");
    if(G.streak>=3){$("hudStreak").style.display="block";$("hudStreak").textContent="🔥 x"+G.streak;}
    if(ending){window.AIBAHeroMoments?.onSpeedFinish(b);updateRackRushHUD();updJumbo();finishRackRushSpeed(b);return;}
    if(!cfg.final&&!rush.levelCleared&&rush.levelScore>=target){rush.levelCleared=true;rackRushClearFlash();}
    updateRackRushHUD();updJumbo();return;
  }
  if(G.mode==="battle"){
    if(G.state!=="battle"||G.battleOver)return;
    if(b.super)battleConsumeSuperChance(b);
    else battleNoteNormalScore();
    const _pm=G.score,_po=G.battleOppScore;
    G.score+=b.val;G.streak++;G.missRun=0;
    bloomOnScore(b.val);
    G.stats.best=Math.max(G.stats.best,G.streak);
    if(b.super)G.stats.deepM++;
    $("scoreNum").textContent=Math.min(G.score,BATTLE_TARGET);
    pulseNet(1,b.netDir);madeShotSound(b);
    const special=b.deep&&!b.super;
    const big=b.super||special||G.streak>=5;
    if(big)broadcastSting((b.super||special)?"danger":"score");
    cheerSound(big);G.cheer=Math.min(1,G.cheer+(big?1:0.6));
    if(navigator.vibrate)navigator.vibrate(big?[20,30,20]:18);
    popScore("+"+b.val,b.super?"#ffd23f":(special?"#54e05a":"#7CFC6B"));
    const ending=G.score>=BATTLE_TARGET;
    if(ending)beginFinalAudioWindow();
    const momentumSpoke=!ending&&triggerMakeRunVoice();
    if(!momentumSpoke)toast((b.super?"中场10分! ":(special?"彩球5分! ":""))+CHEERS[(Math.random()*CHEERS.length)|0]+(G.streak>=4?" x"+G.streak:""),b.super?"#ffd23f":(special?"#54e05a":"#7CFC6B"));
    if(!ending&&b.super)gameDjSay("中场超远,十分到手!","special",2.2);
    else if(!ending&&special)gameDjSay("彩球点,五分命中!","special",2.0);
    if(G.streak>=3){$("hudStreak").style.display="block";$("hudStreak").textContent="🔥 x"+G.streak;}
    if(!ending){battleCheckSuperMilestones();battleScoreCallout(_pm,_po);}
    updBattleUI();updJumbo();
    if(ending){finishBattle(true,b);return;}
    checkBattleOvertake(_pm,_po);
    return;
  }
  const prev=G.score;
  G.score+=b.val;G.streak++;G.missRun=0;
  bloomOnScore(b.val);
  G.stats.best=Math.max(G.stats.best,G.streak);
  if(b.money)G.stats.moneyM++;
  if(b.deep)G.stats.deepM++;
  $("scoreNum").textContent=G.score;
  // 反超检测 → 排队特写
  if(G.score>=CUTAWAY_MIN_SCORE){
    G.posted.forEach(p=>{
      if(!p.cut&&prev<=p.score&&G.score>p.score){p.cut=true;G.cutQ.push(p);}
    });
  }
  updTargetUI();
  pulseNet(1,b.netDir);madeShotSound(b);
  const big=b.deep||b.val>=2||G.streak>=5;
  if(big)broadcastSting(b.deep?"danger":"score");
  cheerSound(big);G.cheer=Math.min(1,G.cheer+(big?1:0.6));
  if(navigator.vibrate)navigator.vibrate(big?[20,30,20]:18);
  popScore("+"+b.val,b.deep?"#54e05a":(b.money?"#ffd23f":"#7CFC6B"));
  const endingRound=G.seq&&G.shotIdx>=G.seq.length;if(endingRound){beginFinalAudioWindow();if(G.mode==="contest"&&currentScenePreset==="indoor"&&typeof extPlay==="function")extPlay("crowdFinalMake");}
  const momentumSpoke=!endingRound&&triggerMakeRunVoice();
  if(!momentumSpoke){
    toast((b.deep?"⚡ 深远三分! ":"")+CHEERS[(Math.random()*CHEERS.length)|0]+(G.streak>=4?" 🔥x"+G.streak:""));
    if(Math.random()<.36)window.playerReaction?.("exclaimMake");
  }
  if(!endingRound&&b.deep)gameDjSay("深远三分!","special",2.0);
  if(G.streak>=3){$("hudStreak").style.display="block";$("hudStreak").textContent="🔥 x"+G.streak;}
  updJumbo();
}
function missBall(){
  G.streak=0;$("hudStreak").style.display="none";
  globalThis.AIBARainforest?.onShotResult?.(false);
  if(Math.random()<.32)window.playerReaction?.("exclaimMiss");
  triggerStreetCrowdReaction("miss",0);
  if(G.mode==="panoramic"){
    if(window.AIBAPanoramic&&AIBAPanoramic.onShotResult)AIBAPanoramic.onShotResult(false);
    if(Math.random()<0.35)aww();
    const e=G.lastErr||0;
    toast(e>0?"发力略大 · 稍微早一点松手":"发力略轻 · 等起跳顶点出手","#ff8d7a");
    return;
  }
  if(G.practice){
    const e=G.lastErr||0;
    toast(e>0?"发力过猛 · 跳过头才松手了":"出手太早 · 等跳到最高点","#ff8d7a");
    return;
  }
  if(G.mode==="battle"){
    if(G.state!=="battle"||G.battleOver)return;
    G.missRun=(G.missRun||0)+1;noteResultMissRun();
    if(Math.random()<0.45)aww();
    if(triggerMissRunVoice()){updBattleUI();return;}
    toast(MISSES[(Math.random()*MISSES.length)|0],"#ff8d7a");
    updBattleUI();
    return;
  }
  if(G.mode==="rackrush"){
    if(!G.rush||G.state!=="rackrush")return;
    G.missRun=(G.missRun||0)+1;noteResultMissRun();if(Math.random()<.35)aww();
    if(triggerMissRunVoice()){updateRackRushHUD();return;}
    if(Math.random()<.35)toast(MISSES[(Math.random()*MISSES.length)|0],"#ff8d7a");
    updateRackRushHUD();return;
  }
  G.missRun=(G.missRun||0)+1;noteResultMissRun();if(G.mode==="contest"&&G.seq&&G.shotIdx>=G.seq.length){if(currentScenePreset==="indoor"&&typeof extPlay==="function")extPlay("crowdFinalMiss");}else{if(Math.random()<0.45)aww();}if(triggerMissRunVoice())return;
  // 连续打铁 → 对手垃圾话
  if(G.missRun>=2&&G.opponents.length&&Math.random()<0.35){
    const o=G.opponents[(Math.random()*G.opponents.length)|0];
    const tt=TALK_TAUNT[(Math.random()*TALK_TAUNT.length)|0];
    toast(o.n+":「"+tt+"」","#ff8d7a");
    rivalSay(o,tt);
  }else if(Math.random()<0.5)toast(MISSES[(Math.random()*MISSES.length)|0],"#ff8d7a");
}
/* 真实物理球：出手时已经预演完整条轨迹，这里按时间播放，并在碰撞发生的那一刻
   触发声音、震动、得分/失手——不再是"到点统一结算"。 */
const PHYS_SAMPLE={x:0,y:0,z:0,wx:0,wy:0,wz:0};
/* 三分大赛 AI 表演的球进了（旧系统与物理共用） */
function silentBallMade(b){
  triggerStreetCrowdReaction("make",b.val);
  pulseNet(1,b.netDir);sSwish();applause(0.3,1.2);if(Math.random()<0.22)boo(1.2);G.cheer=Math.min(1,G.cheer+0.4);
  show.score+=b.val;$("showScore").textContent=show.score;
  popScore("+"+b.val,b.deep?"#54e05a":(b.money?"#ffd23f":"#7CFC6B"));
  if(typeof announceAIShowResult==="function")announceAIShowResult(b,true);
  b.made=true;
}
function physicsBallEvent(b,e){
  const fx=globalThis.AIBAHoopDynamics,haptic=typeof impactHaptic==="function"?impactHaptic:playerRimHaptic;
  const sfx=(kind,fallback)=>{if(typeof impactSfx==="function")impactSfx(kind,e.impulse,e);else fallback();};
  switch(e.type){
    case "rim":
      if(fx)fx.impact("rim",e);
      if(globalThis.AIBARainforest?.impulse)globalThis.AIBARainforest.impulse(e.x??HOOP.x,e.y??HOOP.y,e.z??HOOP.z,Math.max(2.4,Math.min(5.2,(e.impulse||2.6)*1.25)),"rim");
      if(globalThis.AIBARainforest?.phantomState?.()?.active)globalThis.AIBARainforest.spawnPurpleSparks(e.x??HOOP.x,e.y??HOOP.y,e.z??HOOP.z);
      if(globalThis.AIBAWorldWonders?.lunarImpulse)globalThis.AIBAWorldWonders.lunarImpulse(e.x??HOOP.x,e.y??HOOP.y,e.z??HOOP.z,Math.max(2.2,Math.min(5.0,(e.impulse||2.5)*1.2)),"rim");
      if(globalThis.AIBAMeadowCourt?.triggerHoopPetals)globalThis.AIBAMeadowCourt.triggerHoopPetals("rim",e.impulse||2.6);
      if(globalThis.AIBAWorldPlaces?.hoopImpact)globalThis.AIBAWorldPlaces.hoopImpact("rim",e.x??HOOP.x,e.y??HOOP.y,e.z??HOOP.z,e.impulse||2.6);
      haptic(b,e.impulse);
      b.rimHitCount=(b.rimHitCount||0)+1;
      if(e.hitIndex==null)e.hitIndex=b.rimHitCount-1;
      // 第一次碰筐：进球的涮筐播"筐响进"，其余播打铁；后续每一次弹跳按 hitIndex 与真实冲量动态变调衰减
      if(!b.rimSoundPlayed){
        b.rimSoundPlayed=true;
        const make=b.willMake&&b.outcome==="rattle";
        sfx(make?"rimMake":"rim",make?sRimMake:sClank);
        document.documentElement.dataset.lastRimSound=make?"make":"miss";
      }else if(e.impulse>.32)sfx("rim",sClank);
      break;
    case "board":case "connector":
      if(fx)fx.impact(e.type,e);
      if(globalThis.AIBARainforest?.impulse)globalThis.AIBARainforest.impulse(e.x??HOOP.x,e.y??(HOOP.y+.35),e.z??(HOOP.z-.35),Math.max(1.8,Math.min(4.2,(e.impulse||2.2)*1.05)),"board");
      if(globalThis.AIBAWorldWonders?.lunarImpulse)globalThis.AIBAWorldWonders.lunarImpulse(e.x??HOOP.x,e.y??(HOOP.y+.35),e.z??(HOOP.z-.35),Math.max(1.8,Math.min(4.0,(e.impulse||2.1)*1.0)),"board");
      if(globalThis.AIBAMeadowCourt?.triggerHoopPetals)globalThis.AIBAMeadowCourt.triggerHoopPetals("board",e.impulse||2.4);
      if(globalThis.AIBAWorldPlaces?.hoopImpact)globalThis.AIBAWorldPlaces.hoopImpact("board",e.x??HOOP.x,e.y??(HOOP.y+.35),e.z??(HOOP.z-.35),e.impulse||2.4);
      sfx("board",sBoard);haptic(b,e.impulse);break;
    case "support":fx?.impact("support",e);sfx("support",sBoard);break;
    case "scenery":sfx("floor",sBounce);break;
    case "floor":
      if(b.cosmic&&b.groundImpact&&!b.bounces){
        cosmicGroundFX.land(b.groundImpact,b.mesh);
        b.mesh.visible=false;b.blob.visible=false;
        b.bounces++;splashMeadowBall(e.x,e.z,e.impulse);break;
      }
      b.bounces++;splashMeadowBall(e.x,e.z,e.impulse);sfx("floor",sBounce);break;
    case "made":
      if(b.made)break;
      b._madeEvent=e;
      if(b.cosmic)fx?.impact("cosmic",e);
      if(globalThis.AIBARainforest?.impulse)globalThis.AIBARainforest.impulse(HOOP.x,HOOP.y,HOOP.z,4.2,"made");
      if(globalThis.AIBAWorldWonders?.lunarImpulse)globalThis.AIBAWorldWonders.lunarImpulse(HOOP.x,HOOP.y,HOOP.z,4.2,"made");
      if(globalThis.AIBAMeadowCourt?.triggerHoopPetals)globalThis.AIBAMeadowCourt.triggerHoopPetals("made",3.6);
      if(globalThis.AIBAWorldPlaces?.hoopImpact)globalThis.AIBAWorldPlaces.hoopImpact("made",HOOP.x,HOOP.y,HOOP.z,3.8);
      if(b.opp){oppScore(b);b.made=true;}
      else if(b.silent)silentBallMade(b);
      else madeBall(b);
      break;
    case "decided":
      if(b.willMake)break;
      if(b.opp)triggerStreetCrowdReaction("oppMiss",0);
      else if(b.silent){if(typeof announceAIShowResult==="function")announceAIShowResult(b,false);}
      else{missBall();if(b.outcome==="rattleout")toast("😱 涮筐而出!","#ff8d7a");}
      break;
  }
}
function updPhysicsBall(b,dt,index){
  const PHYS=globalThis.AIBABallPhysics;
  const lt=b.t-(b.pathT0||0);                     // 重新模拟过的球，轨迹从 pathT0 开始
  const s=PHYS.sampleAt(b.path,lt,PHYS_SAMPLE);
  b.mesh.position.set(s.x,s.y,s.z);
  // 50% goofy Gengar hoop-block when ball approaches the rim during rainforest haunting!
  if(b._gengarBlockArmed&&!b._gengarBlocked&&!b.made&&s.z<=HOOP.z+0.92&&s.z>=HOOP.z-0.45&&s.y>=HOOP.y-0.12&&s.y<=HOOP.y+1.15&&Math.abs(s.x-HOOP.x)<0.68){
    b._gengarBlocked=true;
    const pose=b._gengarBlockPose||"belly";
    globalThis.AIBARainforest?.triggerGoofyBlock?.(pose);
    const msg={
      belly:"👻 耿鬼躺在篮筐上用胖肚子把球顶飞了！",
      kick:"👻 耿鬼蹲在篮筐上飞起一脚踢飞！",
      headbutt:"👻 耿鬼探头一记铁头功把球顶开！",
      slap:"👻 耿鬼伸出鬼手一巴掌把球扇飞！"
    }[pose];
    if(typeof toast==="function")toast(msg,"#c066ff");
    if(typeof impactSfx==="function")impactSfx("rim",3.6,b.mesh.position);
    const side=s.x>=HOOP.x?1:-1;
    resimPhysicsBall(b,[s.x,s.y,s.z],[side*(2.6+Math.random()*1.8),3.2+Math.random()*1.6,3.4+Math.random()*2.0],[rnd(-8,8),rnd(-8,8),rnd(-8,8)],b.t);
    return false;
  }
  /* 画面上的球从手里出发，模拟从标准出手点出发，两者的差在飞行开头收掉。
     用 1-smoothstep（起点斜率为 0），时长约为上升段的四成：原来 .18s 的 k² 起点斜率最大，
     手比标准出手点高时，球一离手先被往下拽、再爬回轨道——完美球的尾迹在这里拐一下。 */
  if(b.visualOffset){const F=b.visualFade||(b.visualFade=clamp(((b.tf||1)-(b.pathT0||0))*.4,.25,.5));
    if(lt<F){const u=lt/F,k=1-u*u*(3-2*u);b.mesh.position.addScaledVector(b.visualOffset,k);}}
  const omega=b._pathOmega||(b._pathOmega=new THREE.Vector3());
  omega.set(s.wx,s.wy,s.wz);rotateBallWorld(b,omega,dt,1);
  while(b.evi<b.events.length&&b.events[b.evi].t<=lt)physicsBallEvent(b,b.events[b.evi++]);
  if(b===cosmicBall&&b.t>=cosmicViewEnd(b)){
    cosmicBall=null;
    const finish=b.afterCosmicView;
    b.afterCosmicView=null;
    finish?.();
  }
  if(b.t>=b.endT){
    if(b.rushRunId)window.queueRackRushReturn?.(b);
    scene.remove(b.mesh);scene.remove(b.blob);
    if(!b.silent)G.shots.push(b);
    balls.splice(index,1);return true;
  }
  return false;
}
function updBalls(frameDt){
  for(let i=balls.length-1;i>=0;i--){
    const b=balls[i];
    const dt=b===cosmicBall?cosmicFlightStep(b.t,frameDt,b.groundImpact):frameDt*heroBallRate(b);
    b.t+=dt;
    if(b.phase==="path"){
      if(updPhysicsBall(b,dt,i))continue;
    }else if(b.phase==="fly"){
      const t=Math.min(b.t,b.tf);
      b.mesh.position.set(b.p0.x+b.v0.x*t,b.p0.y+b.v0.y*t-4.9*t*t,b.p0.z+b.v0.z*t);
      spinBall(b,dt,1);
      if(b.t>=b.tf){
        const vy=b.v0.y-9.8*b.tf;
        if(b.outcome==="swish"){
          if(globalThis.AIBARainforest?.impulse)globalThis.AIBARainforest.impulse(HOOP.x,HOOP.y,HOOP.z,4.2,"made");
          if(globalThis.AIBAMeadowCourt?.triggerHoopPetals)globalThis.AIBAMeadowCourt.triggerHoopPetals("made",3.6);
          if(globalThis.AIBAWorldPlaces?.hoopImpact)globalThis.AIBAWorldPlaces.hoopImpact("made",HOOP.x,HOOP.y,HOOP.z,3.8);
          if(b.opp){
            oppScore(b);b.made=true;
          }else if(b.silent)silentBallMade(b);
          else madeBall(b);
          b.phase="fall";
          b.vel.copy(postNetVelocity(b,vy));
          b.mesh.position.set(HOOP.x+rnd(-.04,.04),HOOP.y-0.05,HOOP.z+rnd(-.04,.04));
        }else if(b.outcome==="bank"){
          if(globalThis.AIBARainforest?.impulse)globalThis.AIBARainforest.impulse(HOOP.x,HOOP.y+.35,HOOP.z-.35,3.2,"board");
          if(globalThis.AIBAMeadowCourt?.triggerHoopPetals)globalThis.AIBAMeadowCourt.triggerHoopPetals("board",3.4);
          if(globalThis.AIBAWorldPlaces?.hoopImpact)globalThis.AIBAWorldPlaces.hoopImpact("board",HOOP.x,HOOP.y+.35,HOOP.z-.35,3.2);
          AIBAHoopDynamics.impact("board",{x:b.mesh.position.x,y:HOOP.y+.35,z:-8.56,impulse:3.2});
          impactSfx("board",3.2,b.mesh.position);b.phase="bankdrop";b.bt=0;
          b.bFrom=b.mesh.position.clone();
        }else if(b.outcome==="rattle"||b.outcome==="rattleout"){
          if(globalThis.AIBARainforest?.impulse)globalThis.AIBARainforest.impulse(HOOP.x,HOOP.y,HOOP.z,3.8,"rim");
          if(globalThis.AIBAMeadowCourt?.triggerHoopPetals)globalThis.AIBAMeadowCourt.triggerHoopPetals("rim",3.8);
          if(globalThis.AIBAWorldPlaces?.hoopImpact)globalThis.AIBAWorldPlaces.hoopImpact("rim",HOOP.x,HOOP.y,HOOP.z,3.8);
          playerRimHaptic(b);b.rin=b.outcome==="rattle";playRimImpactSound(b,b.rin);b.phase="rattle";b.rt=0;
          b.ra=Math.atan2(b.mesh.position.z-HOOP.z,b.mesh.position.x-HOOP.x);
          b.rdir=Math.random()<.5?1:-1;
        }else if(b.outcome==="rimout"){
          if(globalThis.AIBARainforest?.impulse)globalThis.AIBARainforest.impulse(HOOP.x,HOOP.y,HOOP.z,3.6,"rim");
          if(globalThis.AIBAMeadowCourt?.triggerHoopPetals)globalThis.AIBAMeadowCourt.triggerHoopPetals("rim",3.6);
          if(globalThis.AIBAWorldPlaces?.hoopImpact)globalThis.AIBAWorldPlaces.hoopImpact("rim",HOOP.x,HOOP.y,HOOP.z,3.6);
          playerRimHaptic(b);playRimImpactSound(b,false);if(b.opp)triggerStreetCrowdReaction("oppMiss",0);else if(b.silent){if(typeof announceAIShowResult==="function")announceAIShowResult(b,false);}else missBall();b.phase="free";
          const d=V3(b.mesh.position.x-HOOP.x,0,b.mesh.position.z-HOOP.z).normalize();
          b.vel.set(d.x*rnd(1.2,2.2)+rnd(-.6,.6),rnd(2.4,3.6),d.z*rnd(1.2,2.2)+rnd(-.6,.6));
        }else{
          if(b.dramaticMiss){
            playerRimHaptic(b);playRimImpactSound(b,false);
            if(b.opp)triggerStreetCrowdReaction("oppMiss",0);
            else if(b.silent){if(typeof announceAIShowResult==="function")announceAIShowResult(b,false);}
            else{missBall();toast("🫳 偏出擦框!","#ff8d7a");}
            b.phase="free";
            const d=V3(b.mesh.position.x-HOOP.x,0,b.mesh.position.z-HOOP.z).normalize();
            b.vel.set(d.x*rnd(1.4,2.4),rnd(2.2,3.2),d.z*rnd(1.4,2.4));
          }else{
            if(b.opp)triggerStreetCrowdReaction("oppMiss",0);else if(b.silent){if(typeof announceAIShowResult==="function")announceAIShowResult(b,false);}else missBall();b.phase="free";
            b.vel.set(b.v0.x,vy,b.v0.z);
          }
        }
      }
    }else if(b.phase==="rattle"){
      b.rt+=dt;const k=Math.min(1,b.rt/0.55);
      const sink=b.rin?0.45*k*k:0.18*k;
      const ang=b.ra+b.rt*9*b.rdir,rad=b.rin?0.2*(1-k):0.2;
      b.mesh.position.set(HOOP.x+Math.cos(ang)*rad,HOOP.y+0.08-sink,HOOP.z+Math.sin(ang)*rad);
          spinBall(b,dt,.62);b.mesh.rotation.y+=dt*3.5;
      if(k>=1){
        if(b.rin){madeBall(b);b.phase="fall";b.vel.set(0,-1.6,0);}
        else{
          playerRimHaptic(b);playRimImpactSound(b,false);missBall();toast("😱 涮筐而出!","#ff8d7a");b.phase="free";
          const d=V3(Math.cos(b.ra+b.rt*9*b.rdir),0,Math.sin(b.ra+b.rt*9*b.rdir)).normalize();
          b.vel.set(d.x*rnd(1.4,2.4),rnd(2.0,3.0),d.z*rnd(1.4,2.4));
        }
      }
    }else if(b.phase==="bankdrop"){
      b.bt+=dt;const k=Math.min(1,b.bt/0.38);
      b.mesh.position.set(
        b.bFrom.x+(HOOP.x-b.bFrom.x)*k,
        b.bFrom.y+(HOOP.y-0.05-b.bFrom.y)*(k*k),
        b.bFrom.z+(HOOP.z-b.bFrom.z)*k);
          spinBall(b,dt,.58);
      if(k>=1){madeBall(b);toast("🔨 打板入网!","#ffd23f");b.phase="fall";b.vel.set(0,-1.8,0);}
    }else if(b.phase==="roll"){
      const p=b.mesh.position,drag=Math.exp(-BALL_FLOOR_PHYSICS.rollDrag*dt);
      p.x+=b.vel.x*dt;p.z+=b.vel.z*dt;p.y=BALL_FLOOR_PHYSICS.y;
      b.vel.x*=drag;b.vel.z*=drag;b.vel.y=0;
      rollBall(b,dt);
      b.rollT=(b.rollT||0)+dt;b.life-=dt;
      if(b.life<=0||(b.rollT>=BALL_FLOOR_PHYSICS.rollLife&&Math.hypot(b.vel.x,b.vel.z)<.12)){
        if(b.rushRunId)window.queueRackRushReturn?.(b);
        scene.remove(b.mesh);scene.remove(b.blob);
        if(!b.silent)G.shots.push(b);
        balls.splice(i,1);continue;
      }
    }else{ // fall / free
      b.vel.y-=9.8*dt;
      b.mesh.position.addScaledVector(b.vel,dt);
      spinBall(b,dt,.42);
      const p=b.mesh.position;
      // backboard
      if(b.phase==="free"&&b.vel.z<0&&p.z<(-8.5+SHOT_BALL_RADIUS)&&p.z>(-8.78-SHOT_BALL_RADIUS)){
        const onBoard=currentScenePreset==="rainforest"?AIBABallPhysics.hitsRainforestBoard(p.x,p.y):
          currentScenePreset==="lunarCrater"?AIBABallPhysics.hitsLunarBoard(p.x,p.y):
          Math.abs(p.x)<(.98+SHOT_BALL_RADIUS)&&p.y>(2.9-SHOT_BALL_RADIUS)&&p.y<(4.1+SHOT_BALL_RADIUS);
        if(onBoard){
          p.z=-8.5;const force=-b.vel.z;b.vel.z*=-0.45;
          AIBAHoopDynamics.impact("board",{x:p.x,y:p.y,z:p.z,impulse:force});
          impactSfx("board",force,p);
        }
      }
      // floor
      if(p.y<BALL_FLOOR_PHYSICS.y&&b.vel.y<0){
        p.y=BALL_FLOOR_PHYSICS.y;
        const force=-b.vel.y;
        splashMeadowBall(p.x,p.z,force);
        if(resolveFloorBounce(b))impactSfx("floor",force,p);
      }
      b.life-=dt;
      if(b.life<=0){
        if(b.rushRunId)window.queueRackRushReturn?.(b);
        scene.remove(b.mesh);scene.remove(b.blob);
        if(!b.silent)G.shots.push(b);
        balls.splice(i,1);continue;
      }
    }
    if(b.cosmic&&b.t<b.tf)AIBACometTrail.emitFire(b.mesh.position,b);
    else if(b.perfect&&(b.phase==="fly"||(b.phase==="path"&&b.t<b.tf)))emitFire(b.mesh.position);
    else if((globalThis.AIBARainforest?.fireflyTrailMix?.()||0)>.25&&(b.phase==="fly"||(b.phase==="path"&&b.t<b.tf)))emitFire(b.mesh.position);
    b.blob.position.set(b.mesh.position.x,0.02,b.mesh.position.z);
    const s=clamp(1.4-b.mesh.position.y*0.12,0.3,1.4);
    b.blob.scale.set(s,s,1);
    if(b.cosmic&&b.rec.length&&b.t-b.rec[b.rec.length-1][0]<1/60)continue;
    if(b.rec.length<(b.cosmic?560:240))b.rec.push([b.t,b.mesh.position.x,b.mesh.position.y,b.mesh.position.z]);
  }
}

window.AIBA.runtime.register("gameplay:shots",Object.freeze({
  balls,battleShot,curShot,shotBase,shotMat,shotIdeal,isSameShotSpot,buildSeq,setHandBall,
  updPowerUI,updDotsUI,startCharge,doRelease,releaseShot,readyBall,playRimImpactSound,madeBall,missBall,updBalls
}));
