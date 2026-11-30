/* ---------------- shot motion V2 (可完全回退) ----------------
   原版动作全部保留在 index.html 内联脚本中作为兜底；本模块在主脚本之后
   加载，通过覆盖全局函数提供 V2 动作，localStorage `aiba_motion_v2`=off
   或更衣室开关即可完整恢复原版（函数、球的挂点、第一人称手全部还原）。

   V2 内容：
   1) 球贴手：第三人称把球挂到投篮手腕掌心处，蓄力/举球/出手全程跟手。
   2) 第一人称共享骨架：原手模隐藏(可还原)，镜像第三人称球员的真实双臂、
      肘腕、手掌、手指与装备，同一帧姿势从任何镜头观看都一致。
   3) 顶点即落：接线 AIBAShotPhysics(v1.52 已实现但未接入)——蓄力过顶后
      人物按时间轴自然下落，落地前自动出手并按严重晚释放/短球惩罚。
   4) 实体篮板：飞行段做线段穿越检测，过力平射被篮板正面弹回(算投失)；
      极端力度交给球体碰撞模拟，保留打板入网的轨迹。 */
(function(global){
  "use strict";

  const LS_KEY="aiba_motion_v2";
  const clampN=(v,a,b)=>Math.max(a,Math.min(b,v));

  /* ---- 篮板实体参数(与内联 free 阶段碰撞常量一致) ---- */
  const BOARD_Z=-8.5,BOARD_HALF_W=0.98,BOARD_Y_MIN=2.9,BOARD_Y_MAX=4.1;
  const BOUNCE_K=0.42;          // 篮板反弹衰减

  let on=true;
  try{on=localStorage.getItem(LS_KEY)!=="off";}catch(e){}
  function save(){try{localStorage.setItem(LS_KEY,on?"on":"off");}catch(e){}}

  /* ================= 第一人称 V2：第三人称双臂的显示镜像 ================= */
  const FLOW_FOLLOW_FADE=0.5,FLOW_FOLLOW_HOLD=0.6;
  const FOLLOW_EXTEND=0.105,BALL_RELEASE_AT=0.092,FOLLOW_HOLD=0.24,FOLLOW_FADE=0.38;
  let fpRig=null,fpHidden=[],fpBallHome=null,followAge=0,followActive=false,followLong=false;
  /* 投篮后自然余韵状态(仅作用于出手后与落地缓冲，绝不触碰 P.pos 或蓄力/出手关键帧)：
     1) 手回落后按原地跳或前跳选择不同的后摆幅度
     2) 约 55% 跳投带半步前跳(0.28~0.44m)，落地后走 1–2 个短倒步退回原位
     3) 原地跳投落地带脚腕/膝盖弹性双缓冲(像弹簧轻轻弹两下再站稳) */
  function dampedSwing(frequency,damping){
    const angular=frequency*Math.PI;
    const peak=Math.atan2(angular,damping)/angular;
    const scale=1/(Math.sin(angular*peak)*Math.exp(-damping*peak));
    return phase=>Math.sin(angular*phase)*Math.exp(-damping*phase)*scale;
  }
  const shootingArmSwing=dampedSwing(1.38,1.90),guideArmSwing=dampedSwing(1.32,2.05);
  let shotTailSequence=null;
  const shotTail={
    active:false,armActive:false,armT:0,armDur:0.62,armSwing:0,guideSwing:0,armRoll:0.04,
    hasSweep:false,sweepDist:0,sweepCur:0,sweepPeak:0,landed:false,landAge:0,
    springT:-1,springDur:0.74,springFreq:12.6,springAmp:1.0,
    recovering:false,recoveryStart:0,recoveryDistance:0,recoveryTraveled:0,recoveryTime:0,
    recoveryDuration:0,recoverySpeed:0,recoveryBlend:0,recoverySteps:1,recoveryStepLength:0,
    recoveryPeak:0,recoveryAccelT:0,recoveryCruiseT:0,recoveryDecelT:0,
    recoveryRig:{phase:0,idleT:0,lean:0}
  };
  function resetShotTail(){
    shotTail.active=false;shotTail.armActive=false;shotTail.armT=0;
    shotTail.hasSweep=false;shotTail.sweepDist=0;shotTail.sweepCur=0;shotTail.sweepPeak=0;
    shotTail.landed=false;shotTail.landAge=0;shotTail.springT=-1;
    shotTail.recovering=false;shotTail.recoveryStart=0;shotTail.recoveryDistance=0;
    shotTail.recoveryTraveled=0;shotTail.recoveryTime=0;shotTail.recoveryDuration=0;
    shotTail.recoverySpeed=0;shotTail.recoveryBlend=0;shotTail.recoverySteps=1;shotTail.recoveryStepLength=0;
    shotTail.recoveryPeak=0;shotTail.recoveryAccelT=0;shotTail.recoveryCruiseT=0;shotTail.recoveryDecelT=0;
    shotTail.recoveryRig.phase=0;shotTail.recoveryRig.idleT=0;shotTail.recoveryRig.lean=0;
  }
  function seedShotTail(){
    const r=()=>Math.random();
    shotTailSequence=G.seq;
    shotTail.active=true;
    shotTail.armActive=false;
    shotTail.armT=0;
    shotTail.armDur=0.48+r()*0.14;                // 落地后约半秒，双手后摆再回到身侧
    const swingRoll=r(),guideRoll=r();
    shotTail.armRoll=(r()-0.5)*0.08;
    shotTail.hasSweep=r()<0.55;                   // 约一半跳投带半步前跳，另一半原地弹性双缓冲
    const swingDegrees=21+swingRoll*4;
    shotTail.armSwing=swingDegrees*Math.PI/180;
    shotTail.guideSwing=Math.max(20,swingDegrees-1-guideRoll)*Math.PI/180;
    shotTail.sweepDist=shotTail.hasSweep?(0.28+r()*0.16):0;
    shotTail.sweepCur=0;shotTail.sweepPeak=0;
    shotTail.landed=false;shotTail.landAge=0;
    shotTail.springT=-1;
    shotTail.springDur=0.72+r()*0.18;             // 0.72~0.90s 弹簧双缓冲
    shotTail.springFreq=11.4+r()*2.6;
    shotTail.springAmp=shotTail.hasSweep?(0.48+r()*0.20):(0.88+r()*0.28);
    shotTail.recovering=false;shotTail.recoveryStart=0;shotTail.recoveryDistance=0;
    shotTail.recoveryTraveled=0;shotTail.recoveryTime=0;shotTail.recoveryDuration=0;
    shotTail.recoverySpeed=0;shotTail.recoveryBlend=0;shotTail.recoverySteps=1;shotTail.recoveryStepLength=0;
    shotTail.recoveryPeak=0;shotTail.recoveryAccelT=0;shotTail.recoveryCruiseT=0;shotTail.recoveryDecelT=0;
    shotTail.recoveryRig.phase=0;shotTail.recoveryRig.idleT=0;shotTail.recoveryRig.lean=0;
  }
  function beginShotRecovery(){
    const distance=Math.max(0,shotTail.sweepCur);
    if(distance<.006){shotTail.sweepCur=0;return;}
    const accel=2.2,decel=2.8,maxSpeed=.68;
    const peak=Math.min(maxSpeed,Math.sqrt(2*distance/(1/accel+1/decel)));
    const accelT=peak/accel,decelT=peak/decel;
    const cruise=Math.max(0,distance-.5*peak*(accelT+decelT));
    shotTail.recovering=true;
    shotTail.recoveryStart=distance;
    shotTail.recoveryDistance=distance;
    shotTail.recoveryTraveled=0;
    shotTail.recoveryTime=0;
    shotTail.recoveryPeak=peak;
    shotTail.recoveryAccelT=accelT;
    shotTail.recoveryCruiseT=cruise/peak;
    shotTail.recoveryDecelT=decelT;
    shotTail.recoveryDuration=accelT+shotTail.recoveryCruiseT+decelT;
    shotTail.recoverySpeed=0;
    shotTail.recoveryBlend=0;
    shotTail.recoverySteps=distance>.24?2:1;
    shotTail.recoveryStepLength=distance/shotTail.recoverySteps;
    shotTail.recoveryRig.phase=0;
    shotTail.recoveryRig.idleT=0;
    shotTail.recoveryRig.lean=0;
  }
  function advanceShotRecovery(dt){
    const s=shotTail,a=2.2,d=2.8,v=s.recoveryPeak;
    s.recoveryTime=Math.min(s.recoveryDuration,s.recoveryTime+dt);
    const t=s.recoveryTime,ta=s.recoveryAccelT,tc=s.recoveryCruiseT;
    let traveled;
    if(t<ta)traveled=.5*a*t*t;
    else if(t<ta+tc)traveled=.5*v*ta+v*(t-ta);
    else{
      const u=Math.min(s.recoveryDecelT,t-ta-tc);
      traveled=.5*v*ta+v*tc+v*u-.5*d*u*u;
    }
    traveled=clampN(traveled,0,s.recoveryDistance);
    const previous=s.sweepCur;
    s.recoveryTraveled=traveled;
    s.sweepCur=Math.max(0,s.recoveryStart-traveled);
    s.recoverySpeed=dt>0?(previous-s.sweepCur)/dt:0;
    const fade=clampN(Math.min(t/.05,(s.recoveryDuration-t)/.05),0,1);
    s.recoveryBlend=ease01(fade);
    if(t>=s.recoveryDuration){
      s.sweepCur=0;s.recovering=false;s.recoverySpeed=0;s.recoveryBlend=0;
    }
  }
  function markShotTailLanded(){
    if(!shotTail.active||shotTail.landed)return;
    shotTail.landed=true;shotTail.landAge=0;shotTail.springT=0;
    if(shotTail.hasSweep)beginShotRecovery();
  }
  let releasePose=null;
  let releaseCurve={dip:0,lift:1,rise:1,jmp:1,over:0},lastPoseCurve=releaseCurve,pendingRelease=null;
  let shotCycleClock=0,shotCycleActive=false,shotCycleReleased=false,shotCycleWasCharging=false;
  let releaseFeetClock=0,releaseFeetLandClock=0,releaseFeetAirClock=0,releaseFeetActive=false,releaseFeetReleased=false,
    releaseFeetLanded=false,releaseFeetAirborne=false,releaseFeetWasCharging=false,releaseFeetPreKick=0,releaseFeetPeakJump=0;
  /* 踢腿时机按真实发力顺序：起跳离地那一刻就开始踢（起跳带动身体转动），到最高点角度最大，
     下落时收回一部分，落地后交给落地姿势。蓄力阶段身体离地靠的是跳跃曲线 jmp（蓄到理想值 = 顶点），
     物理层要到松手才记 airborne，所以起跳段按 jmp 驱动，不再等球出手。 */
  const RELEASE_FEET_KICK_BLEND=BALL_RELEASE_AT,RELEASE_FEET_KICK_WEIGHT=.62,RELEASE_FEET_LAND_BLEND=.18,
    RELEASE_FEET_LAND_HOLD=.18,RELEASE_FEET_RECOVER=.28,RELEASE_FEET_EARLY_RELEASE_LIMIT=.72;
  const RELEASE_OVER_FADE=.12,RELEASE_FEET_GROUND_BAND=.12;
  const ease01=t=>{t=clampN(t,0,1);return t*t*(3-2*t);};
  const mixN=(a,b,k)=>a+(b-a)*k;
  /* 第一人称相机在眼睛后方 0.85,所以自己的肩和上臂会正对镜头。
     手臂垂着时那截圆角肩块就糊在画面底部,看着像"一只没有手腕没有手指的手"。
     真实第一人称视角里本来也看不到自己的肩膀,所以镜像手臂只保留肘部往下。
     注意:只隐藏 fp 镜像体的网格,第三人称的真实球员手臂不受影响。 */
  const FP_HIDDEN_PARTS=["shoulderBlend","upperArm"];
  /* 第一人称只该看到肘部以下。按网格名字点名隐藏(FP_HIDDEN_PARTS)不够用:
     护臂/长袖这类装备是**后加**到大臂上的匿名 Group,名字对不上,于是修好镜像同步之后
     它们就变成一块悬空浮在手边的板子,底下那截前臂还是光的(实测截图确认过)。
     改成按层级判断:凡是不在肘部子树里的网格,一律不在第一人称出现。
     找不到 handRig 时退回名字表,至少不比以前差。 */
  function underNode(node,root){
    for(let p=node;p;p=p.parent)if(p===root)return true;
    return false;
  }
  /* 持球时 pBall 挂在真实投篮手的 ballGrip 上，是手臂子树的一部分。第一人称有自己的显示球 handBall，
     镜像里再拷一份 pBall 就是"手里两个球"。镜像和结构指纹都要把它排除在外。 */
  function isHeldBall(node){return typeof pBall!=="undefined"&&node===pBall;}
  function mirrorArm(source,name){
    const clone=source.clone(true),sourceNodes=[],cloneNodes=[];
    clone.name=name;
    source.traverse(node=>sourceNodes.push(node));
    clone.traverse(node=>cloneNodes.push(node));
    const dropped=sourceNodes.map((node,i)=>isHeldBall(node)?cloneNodes[i]:null).filter(Boolean);
    const keep=sourceNodes.map((node,i)=>!dropped.some(d=>underNode(cloneNodes[i],d)));
    dropped.forEach(node=>{if(node.parent)node.parent.remove(node);});
    // 肘 pivot = handRig 往上走到 clone 的直接子节点
    let elbowRoot=clone.getObjectByName("handRig");
    while(elbowRoot&&elbowRoot.parent&&elbowRoot.parent!==clone)elbowRoot=elbowRoot.parent;
    clone.traverse(node=>{
      node.frustumCulled=false;
      if(!node.isMesh)return;
      node.castShadow=false;node.receiveShadow=false;
      const hide=elbowRoot?!underNode(node,elbowRoot):(FP_HIDDEN_PARTS.indexOf(node.name)>=0);
      if(hide)node.userData.fpAlwaysHidden=true;
    });
    return {source,clone,pairs:sourceNodes.map((node,index)=>[node,cloneNodes[index]]).filter((pair,index)=>keep[index])};
  }
  function mountFpBall(){
    if(!fpRig||!fpRig.ballGrip||typeof handBall==="undefined")return;
    if(!fpBallHome)fpBallHome={parent:handBall.parent,pos:handBall.position.clone(),quat:handBall.quaternion.clone(),scale:handBall.scale.clone()};
    fpRig.ballGrip.add(handBall);
    handBall.position.set(0,0,0);handBall.rotation.set(0,0,0);handBall.scale.set(1,1,1);
  }
  function restoreFpBall(){
    if(!fpBallHome||typeof handBall==="undefined")return;
    fpBallHome.parent.add(handBall);
    handBall.position.copy(fpBallHome.pos);handBall.quaternion.copy(fpBallHome.quat);handBall.scale.copy(fpBallHome.scale);
  }
  /* 镜像是**建立那一刻的深拷贝**,pairs 也按当时的遍历顺序固定死了。
     装备(护臂/长袖/连帽衫)是之后才往 player.arms / player.elbows 里加子节点的,
     加进去的东西镜像里永远不会出现 —— 实测:穿上护臂后真实手臂 27 个节点、
     镜像还是 23 个,于是第三人称看得见衣袖、第一人称还是光胳膊。
     这里记一个结构指纹,每帧比一下,对不上就整体重建。
     指纹只数节点个数:装备的增删一定会改变节点数,而纯粹的姿态变化不会 ——
     刚好是"要不要重建"的判据,又不用每帧做深比较。 */
  function armNodeCount(root){let n=0;(function walk(o){if(isHeldBall(o))return;n++;o.children.forEach(walk);})(root);return n;}   // 球拿起放下不算结构变化
  function armStructureSig(){
    if(!player||!player.arms||!player.arms[0]||!player.arms[1])return "";
    return armNodeCount(player.arms[0])+":"+armNodeCount(player.arms[1]);
  }
  function buildFpRig(){
    if(fpRig||typeof hands==="undefined"||typeof THREE==="undefined"||typeof player==="undefined"||!player.arms||!scene)return;
    // 原相机空间手模保留作经典动作兜底；新版只显示真实球员双臂的镜像。
    /* 只在第一次采集:重建时这些早就是 visible=false 了,再 filter 一次会得到空数组,
       经典手模就再也还原不回来。 */
    if(!fpHidden.length){
      fpHidden=hands.children.filter(c=>c!==handBall&&c.visible!==false);
      fpHidden.forEach(c=>{c.visible=false;});
    }
    const rig=new THREE.Group();rig.name="fpSharedPoseRig";rig.visible=false;
    /* 第一人称的手是真实手臂的克隆,挂在 scene 下 —— **不会**继承球员身上的镜像缩放。
       不在这里补一次,就会出现"第三人称左手投、第一人称右手投"。 */
    if(player.lefty)rig.scale.x=-1;
    const shoot=mirrorArm(player.arms[0],"fpShootingArm");
    const guide=mirrorArm(player.arms[1],"fpGuideArm");
    rig.add(shoot.clone,guide.clone);scene.add(rig);
    fpRig={g:rig,shoot,guide,ballGrip:shoot.clone.getObjectByName("ballGrip"),sig:armStructureSig()};
    mountFpBall();
  }
  /* 骨架结构变了就重建。几何体和材质都是和真实球员**共用引用**的
     (Object3D.clone 不复制它们),所以只能把组从场景里摘掉,绝不能 dispose,
     否则会把第三人称球员的网格一起弄坏。 */
  function rebuildFpRig(){
    if(!fpRig)return;
    const wasVisible=fpRig.g.visible;
    restoreFpBall();
    scene.remove(fpRig.g);
    fpRig=null;
    buildFpRig();
    if(fpRig)fpRig.g.visible=wasVisible;
  }
  function syncArmMirror(mirror){
    mirror.pairs.forEach(pair=>{
      const source=pair[0],clone=pair[1];
      clone.position.copy(source.position);clone.quaternion.copy(source.quaternion);clone.scale.copy(source.scale);
      // 每帧从真实球员同步可见性,但肩/上臂在第一人称永远不出现(见 FP_HIDDEN_PARTS)
      clone.visible=source.visible&&!clone.userData.fpAlwaysHidden;
      if(source.isMesh){clone.geometry=source.geometry;clone.material=source.material;}
    });
  }
  function syncFpRigFromPlayer(){
    if(!fpRig||!player||!player.g)return;
    if(fpRig.sig!==armStructureSig()){rebuildFpRig();if(!fpRig)return;}
    // 复制 rotation（不是 quaternion）：玩家根节点的前倾按身体左右轴算（characters.js localLeanRoot），镜像体用同一套换算
    if(typeof localLeanRoot==="function")localLeanRoot(fpRig.g);
    fpRig.g.position.copy(player.g.position);fpRig.g.rotation.copy(player.g.rotation);fpRig.g.scale.copy(player.g.scale);
    syncArmMirror(fpRig.shoot);syncArmMirror(fpRig.guide);
    // handBall 是第一人称显示副本；位置来自真实投篮手的 ballGrip，不再另写一套持球坐标。
    if(fpRig.ballGrip&&handBall.parent!==fpRig.ballGrip)mountFpBall();
    fpRig.g.updateMatrixWorld(true);
  }
  function setFpRigVisible(v){
    if(!fpRig)return;
    fpRig.g.visible=!!v;
    /* 这里的 on 是模块级总开关(第一人称新手臂启用与否),**不是**参数 v。
       只要新版启用着,相机空间那套经典手模就一直藏着;关掉总开关才放它回来。 */
    fpHidden.forEach(c=>{c.visible=!on;});
  }
  function beginFollow(){
    followAge=0;followActive=true;followLong=false;
    seedShotTail();
  }
  function followForce(){
    if(typeof G!=="undefined"&&Number.isFinite(Number(G.lastShotFollowForce)))
      return clampN(Number(G.lastShotFollowForce),.86,1.18);
    const shot=typeof curShot==="function"?curShot():null;
    return shot&&shot.super?1.15:(shot&&shot.deep!=null?1.08:1);
  }
  function followRecovery(){
    const style=typeof player!=="undefined"&&player&&player.shotStyle;
    const hold=style&&Number.isFinite(style.followHold)?style.followHold:(followLong?FLOW_FOLLOW_HOLD:FOLLOW_HOLD);
    const fade=style&&(style.flow||Number.isFinite(style.followHold))?FLOW_FOLLOW_FADE:FOLLOW_FADE;
    return ease01((followAge-FOLLOW_EXTEND-hold)/fade);
  }
  function followState(dt){
    const force=followForce();
    if(!followActive)return {active:false,extend:0,follow:0,recover:1,age:followAge,force};
    followAge+=Math.max(0,Math.min(.08,dt||0));
    const extend=ease01(followAge/FOLLOW_EXTEND);
    const recover=followRecovery();
    const follow=extend*(1-recover);
    if(recover>=1){
      followActive=false;
      return {active:false,extend:1,follow:0,recover:1,age:followAge,force};
    }
    return {active:true,extend,follow,recover,age:followAge,force};
  }
  /* T台 shot_cycle 用自己的 duration 走完整时间轴；游戏仍掌管蓄力判定、出手
     时刻和落地物理。正常力度下 1.8s 时间轴会在约 0.8s 的出手点落到 T台
     release 标记，出手后继续走落地/恢复；若用户把动作切回 game，这个时钟
     立即清零，原有动作不留下半帧残影。 */
  function resetReleaseFeet(){
    releaseFeetClock=0;releaseFeetLandClock=0;releaseFeetAirClock=0;releaseFeetActive=false;releaseFeetReleased=false;
    releaseFeetLanded=false;releaseFeetAirborne=false;releaseFeetWasCharging=false;
  }
  function resetTstageShotCycle(){
    shotCycleClock=0;shotCycleActive=false;shotCycleReleased=false;shotCycleWasCharging=false;
  }
  function resetShotCycle(){resetTstageShotCycle();resetReleaseFeet();}
  function markShotCycleReleased(){
    if(typeof isTstageShotAnimation!=="function"||!isTstageShotAnimation())return;
    if(!shotCycleActive){shotCycleClock=0;shotCycleActive=true;}
    shotCycleReleased=true;
  }
  function markReleaseFeetReleased(){
    if(typeof isReleaseFeetShotAnimation!=="function"||!isReleaseFeetShotAnimation())return;
    if(!releaseFeetActive){releaseFeetClock=0;releaseFeetActive=true;}
    releaseFeetReleased=true;
  }
  function updateShotCycle(dt,walking){
    if(typeof isTstageShotAnimation!=="function"||!isTstageShotAnimation()||walking){resetTstageShotCycle();return null;}
    const charging=!!G.charging,safeDt=Math.max(0,Math.min(.08,dt||0));
    if(charging&&!shotCycleWasCharging){
      shotCycleClock=0;shotCycleActive=true;shotCycleReleased=false;
    }
    /* 取消蓄力没有 releaseShotV2 标记，不能把半截投篮动作留在身上。 */
    if(!charging&&shotCycleWasCharging&&!shotCycleReleased){resetShotCycle();return null;}
    if(shotCycleActive&&(charging||shotCycleReleased))shotCycleClock+=safeDt;
    shotCycleWasCharging=charging;
    if(!shotCycleActive)return null;
    const duration=typeof tstageShotCycleDuration==="function"?tstageShotCycleDuration():0;
    if(!(duration>0)){resetTstageShotCycle();return null;}
    shotCycleClock=Math.min(duration,shotCycleClock);
    return clampN(shotCycleClock/duration,0,1);
  }
  function updateReleaseFeet(dt,walking,phys,c){
    if(typeof isReleaseFeetShotAnimation!=="function"||!isReleaseFeetShotAnimation()||walking){resetReleaseFeet();return null;}
    const charging=!!G.charging,safeDt=Math.max(0,Math.min(.08,dt||0));
    if(charging&&!releaseFeetWasCharging){
      releaseFeetClock=0;releaseFeetLandClock=0;releaseFeetAirClock=0;releaseFeetActive=true;releaseFeetReleased=false;
      releaseFeetLanded=false;releaseFeetAirborne=false;releaseFeetPreKick=0;releaseFeetPeakJump=0;
    }
    /* 用户松手前取消蓄力时清回原版游戏下肢，不留下半截 release pose。 */
    if(!charging&&releaseFeetWasCharging&&!releaseFeetReleased){resetReleaseFeet();return null;}
    if(!releaseFeetActive){releaseFeetWasCharging=charging;return null;}
    /* 还没出手：站在地上蓄力时不踢；身体一离地（跳跃曲线开始上升）就开始踢，按上升进度加到顶点最大。 */
    const jmpNow=clampN(Number(c&&c.jmp)||0,0,1);
    if(!releaseFeetReleased){
      releaseFeetWasCharging=charging;
      if(!charging||jmpNow<.02){releaseFeetPreKick=0;return null;}
      releaseFeetPreKick=ease01(jmpNow)*RELEASE_FEET_KICK_WEIGHT;releaseFeetPeakJump=Math.max(releaseFeetPeakJump,jmpNow);
      return {released:true,airborne:true,takeoff:true,kickWeight:releaseFeetPreKick,landBlend:0,recover:0};
    }
    releaseFeetClock+=safeDt;
    /* 真实弹道版蹬地途中松手时 airborne 已经为真(这一跳收不住了),但脚还在地上:等真正离地再开始空中的脚型 */
    if(!releaseFeetAirborne&&phys&&phys.airborne&&phys.offGround!==false){
      releaseFeetAirborne=true;releaseFeetAirClock=0;
    }
    if(!releaseFeetAirborne){
      if(!phys?.airborne&&releaseFeetClock>RELEASE_FEET_EARLY_RELEASE_LIMIT){resetReleaseFeet();return null;}
      releaseFeetWasCharging=charging;return null;
    }
    releaseFeetAirClock+=safeDt;
    if(phys&&phys.justLanded){releaseFeetLanded=true;releaseFeetLandClock=0;}
    else if(!releaseFeetLanded&&!phys?.airborne&&releaseFeetClock>RELEASE_FEET_EARLY_RELEASE_LIMIT){
      releaseFeetLanded=true;releaseFeetLandClock=0;
    }
    if(releaseFeetLanded)releaseFeetLandClock+=safeDt;
    const recoverNow=ease01(clampN((releaseFeetLandClock-RELEASE_FEET_LAND_BLEND-RELEASE_FEET_LAND_HOLD)/RELEASE_FEET_RECOVER,0,1));
    if(recoverNow>=1){resetReleaseFeet();return null;}
    releaseFeetWasCharging=charging;
    /* 出手后：接着起跳段已经踢出的量（不从 0 重来）。还在上升就继续加到最大；
       过了顶点按下落进度收回约四成，落地再由 landBlend 交给落地姿势。 */
    releaseFeetPeakJump=Math.max(releaseFeetPeakJump,jmpNow);
    const rising=Math.max(releaseFeetPreKick,ease01(releaseFeetAirClock/RELEASE_FEET_KICK_BLEND)*RELEASE_FEET_KICK_WEIGHT);
    const fallBack=releaseFeetPeakJump>.05?clampN(1-jmpNow/releaseFeetPeakJump,0,1):0;
    const kickWeight=rising*(1-.24*fallBack);
    const landBlend=releaseFeetLanded?ease01(releaseFeetLandClock/RELEASE_FEET_LAND_BLEND):0;
    return {
      released:true,airborne:true,kickWeight,landBlend,recover:recoverNow,
    };
  }
  function captureReleasePose(o){
    releasePose=typeof captureShotPose==="function"?captureShotPose(o):null;
  }
  function captureReleaseCurve(){
    releaseCurve={
      dip:lastPoseCurve.dip||0,lift:lastPoseCurve.lift||0,rise:lastPoseCurve.rise||0,
      jmp:lastPoseCurve.jmp||0,over:lastPoseCurve.over||0
    };
  }
  function visualReleaseCurve(c,state){
    if(!state||!state.active)return c;
    const hold=1-state.recover;
    return Object.assign({},c,{
      dip:mixN(c.dip||0,releaseCurve.dip,hold),
      lift:mixN(c.lift||0,releaseCurve.lift,hold),
      rise:mixN(c.rise||0,releaseCurve.rise,hold)
    });
  }
  function applyFollowThroughPose(o,state,poseOverride){
    if(!state||!state.active)return;
    const pose=poseOverride||releasePose;
    if(typeof applyShotFollowThroughPose==="function")applyShotFollowThroughPose(o,state,pose);
  }
  /* 热身/过场/表演赛期间镜头会被搬去弧顶等机位展示球员，但 CAM.mode 仍是 0，
     挂在相机上的第一人称骨架就会跟着停在半空——看起来是"两只空手悬在弧顶"。
     这些状态一律强制隐藏，不依赖各处记得去改 hands.visible。 */
  const FP_HIDDEN_STATES={pregame:1,aishow:1,cinematic:1,victorycine:1,menu:1,diff:1};
  function animFpRig(){
    if(!fpRig&&on)buildFpRig();
    if(!fpRig)return;
    syncFpRigFromPlayer();
    const cine=typeof G!=="undefined"&&!!FP_HIDDEN_STATES[G.state];
    setFpRigVisible(on&&typeof CAM!=="undefined"&&CAM.mode===0&&hands.visible&&!cine);
  }

  /* ================= 第三人称球贴手 ================= */
  let ballAttached=false,pBallHome=null;
  function attachBall(){
    if(ballAttached||typeof player==="undefined"||typeof pBall==="undefined")return;
    // 新骨架的 ballGrip 是唯一持球/物理出手锚点；禁止再用肘节点上的旧坐标兜底。
    const parent=player.ballGrips&&player.ballGrips[0];
    if(!parent)return;
    if(!pBallHome)pBallHome={parent:pBall.parent,pos:pBall.position.clone()};
    parent.add(pBall);
    pBall.position.set(0,0,0);
    ballAttached=true;
  }
  function detachBall(){
    if(!ballAttached||!pBallHome)return;
    pBallHome.parent.add(pBall);
    pBall.position.copy(pBallHome.pos);
    ballAttached=false;
  }

  /* ================= updPose V2：顶点即落 ================= */
  const origUpdPose=global.updPose;
  function updPoseV2(dt){
    const s=curShot();
    const ideal=s?weatherAdjustedIdeal(s,false):IDEAL;
    poseK=G.charging?G.power/ideal:Math.max(0,poseK-dt*4.5);
    const style=player&&player.shotStyle||null;
    const base=shotCurves(poseK,style);
    const tutorialHold=!!(global.AIBAInteractiveTutorial&&
      typeof global.AIBAInteractiveTutorial.isHoldingRelease==="function"&&
      global.AIBAInteractiveTutorial.isHoldingRelease());
    // v1.52 物理:顶点前沿用原曲线,顶点后接管自然下落;落地前自动出手
    const flowJump=style&&style.flow&&typeof shotFlowJump==="function"?{push:SHOT_FLOW_PUSH,pow:SHOT_FLOW_POW,air:SHOT_FLOW_AIR,lag:SHOT_FLOW_LAG,height:SHOT_FLOW_HEIGHT}:null;
    const phys=AIBAShotPhysics.update({charging:G.charging,power:G.power,paused:tutorialHold,dt,ideal,rate:playerChargeRate(),curve:base,flow:flowJump});
    const rawCurve=phys.curve;
    const nvidiaDrive=(G.myStar?.id==="nvidia23"||G.myStar?.id==="star1"||G.myStar?.id==="star3"||G.myStar?.id==="star15"||G.myStar?.id==="jean")?phys.drive:null;
    player.shotDrive=nvidiaDrive;
    if(G.charging)lastPoseCurve={dip:rawCurve.dip,lift:rawCurve.lift,rise:rawCurve.rise,jmp:rawCurve.jmp,over:rawCurve.over};
    /* 真实弹道版:蹬地途中松手后腿还在继续蹬(物理按时间走完这一跳),出手跟随不能把下蹲/蹬伸/举球冻在松手那一刻,
       否则人会半蹲着悬在空中;跟着实时值走,落地后跟随用的就是腾空末尾的值(腿已蹬直、球已举到位)。 */
    if(flowJump&&phys.airborne&&!G.charging){followLong=true;releaseCurve.dip=rawCurve.dip;releaseCurve.lift=rawCurve.lift;releaseCurve.rise=rawCurve.rise;}
    if(phys.apexCue&&G.charging&&!G.apexed){
      G.apexed=true;
      if(navigator.vibrate)navigator.vibrate(12);
      blip(960,0.03,"square",0.045);
    }
    if(phys.autoRelease&&G.charging){doRelease(true);}
    if(phys.justLanded){
      landT=0.3;
      courtFootstep(Math.max(.48,Math.min(1.2,(phys.landingImpact||1)*.85)));
      markShotTailLanded();
    }
    if(landT>0)landT-=dt;
    let lk=landT>0?Math.sin((0.3-landT)/0.3*Math.PI):0;
    /* 落地弹性双缓冲：初次吃力下压后紧接着两下衰减弹性轻弹，脚腕膝盖像弹簧一样自然收稳 */
    let springBounce=0;
    if(shotTail.springT>=0){
      if(G.charging||P.walking){
        shotTail.springT=-1;
      }else{
        shotTail.springT+=dt;
        const st=shotTail.springT,sd=shotTail.springDur;
        if(st<sd){
          const t1=sd*0.30,t2=sd*0.34,t3=sd*0.36;
          const b1=st<t1?Math.sin((st/t1)*Math.PI)*0.85:0;
          const b2=(st>=t1*0.85&&st<t1*0.85+t2)?Math.sin(((st-t1*0.85)/t2)*Math.PI)*0.52:0;
          const b3=(st>=t1*0.85+t2*0.85&&st<sd)?Math.sin(clampN((st-(t1*0.85+t2*0.85))/Math.max(0.05,t3),0,1)*Math.PI)*0.24:0;
          springBounce=(b1+b2+b3)*shotTail.springAmp;
          lk=Math.max(lk,Math.min(1,springBounce*0.72));
        }else{
          shotTail.springT=-1;
        }
      }
    }
    const landingImpact=phys&&Number.isFinite(phys.landingImpact)?phys.landingImpact:1;
    const follow=followState(dt);
    const c=visualReleaseCurve(rawCurve,follow);
    const catchState=G.passCatch;
    player.shotBalanceSwing=null;
    const tstageShotPhase=updateShotCycle(dt,!!P.walking);
    const releaseFeetPhase=updateReleaseFeet(dt,!!P.walking,phys,c);
    // 接球屈髋：这条才是当前生效的 updPose，不写这里改了也看不见
    /* 蓄力时物理还不算离地，身体走地面公式、被 over 压低；松手后切到空中公式，
       over 那一项若直接丢掉身体会往上弹一下。改成从出手那帧的 over 在 0.12s 内淡出。 */
    const releaseSink=(lastPoseCurve.over||0)*0.28*(1-ease01((follow.age||0)/RELEASE_OVER_FADE));
    /* 真实弹道版的跳高由滞空时长定(高度 = ½g·t²),不是固定 0.55 米 */
    const jumpAmp=0.55*(flowJump?flowJump.height:1);
    P.jump=phys.airborne?Math.max(0,rawCurve.jmp*jumpAmp-releaseSink):Math.max(-0.06,rawCurve.jmp*jumpAmp-rawCurve.over*0.28);
    P.eyeDip=-0.26*c.dip-0.09*lk;
    const stance=shotStanceBlend(c,G.canShoot||G.charging);
    // 第三人称
    player.g.position.set(P.pos.x,0,P.pos.z);
    /* 个人侧身直接加在**现成的** SHOT_STANCE_YAW 上。
       不能单独往 rotation.y 上累加:那是朝向,每帧被整值重写,累加会越转越歪。 */
    const styleTurn=style&&Number(style.turn)||0;
    /* G.pickupTurn 是取球时朝球架转过去的那一下(updPass 里按三拍算好的)。
       它加在**朝向**上而不是姿势里,所以第一人称的视线会跟着一起转过去 ——
       玩家在第一人称下能看见架子、看见自己伸手,而不是球凭空出现在手里。 */
    const pickupTurn=Number(G.pickupTurn)||0;
    /* 侧身和风格 turn 是**世界偏航**,不吃角色身上的局部 X 镜像 —— 左手球员必须显式取反,
       否则身体会朝错的一侧打开(投篮手在左、却仍然向左开肩)。
       pickupTurn 不在这里取反:它的方向已经由球架侧(rackSideFor)决定过一次了,
       再反一次就会转向反方向、背对球架。 */
    const mir=player.lefty?-1:1;
    const aimYaw=(!P.walking&&global.AIBAVisionAim&&typeof global.AIBAVisionAim.yawRad==="function")?global.AIBAVisionAim.yawRad():0;
    player.g.rotation.y=P.face+pickupTurn+aimYaw+(P.walking?0:mir*(SHOT_STANCE_YAW+styleTurn)*stance);
    /* 出手后的前后位移(纯视觉，不改逻辑站位 P.pos)：
       1) 原有球星风格 drift
       2) 随机半步前跳(hasSweep): 起跳顺势往前飘出半步(0.28~0.44m)，落地后走短倒步退回原位 */
    let recoverySpeed=0,recoveryBlend=0;
    if(shotTail.active&&shotTailSequence!==G.seq)resetShotTail();
    if(shotTail.active){
      if(G.charging||P.walking){
        resetShotTail();
      }else{
        if(shotTail.hasSweep){
          const movingInAir=nvidiaDrive?nvidiaDrive.sinceTakeoff>=0:(phys.airborne||rawCurve.jmp>.04);
          if(!shotTail.landed&&movingInAir){
            shotTail.sweepPeak=Math.max(shotTail.sweepPeak,ease01(rawCurve.jmp));
            const targetSweep=shotTail.sweepDist*(0.35+0.65*shotTail.sweepPeak);
            shotTail.sweepCur+=(targetSweep-shotTail.sweepCur)*Math.min(1,dt*9.5);
          }else{
            if(!shotTail.landed&&!phys.airborne&&followAge>0.18)markShotTailLanded();
            if(shotTail.landed){
              if(shotTail.recovering&&shotTail.landAge>=.08){
                advanceShotRecovery(dt);
                recoverySpeed=shotTail.recoverySpeed;
                recoveryBlend=shotTail.recoveryBlend;
              }
            }
          }
        }else if(!shotTail.landed&&!phys.airborne&&followAge>0.22){
          markShotTailLanded();
        }
        // Once the shoes touch down, finish lowering the hands before starting the balance swing.
        if(shotTail.landed)shotTail.landAge+=dt;
        if(shotTail.landed&&shotTail.armT===0&&(follow.recover>=0.48||!follow.active)){
          shotTail.armActive=true;shotTail.armT=0;
        }
        if(shotTail.armActive){
          shotTail.armT+=dt;
          if(shotTail.armT>=shotTail.armDur)shotTail.armActive=false;
        }
        if(shotTail.armT>=shotTail.armDur&&!shotTail.recovering&&shotTail.sweepCur<.005){
          shotTail.active=false;
        }
      }
    }
    const styleDrift=style&&Number(style.drift)||0;
    const totalDrift=(styleDrift&&c.jmp>0?styleDrift*c.jmp:0)+shotTail.sweepCur;
    if(Math.abs(totalDrift)>0.001){
      const dx=HOOP.x-P.pos.x,dz=HOOP.z-P.pos.z,L=Math.hypot(dx,dz)||1;
      player.g.position.x+=dx/L*totalDrift;player.g.position.z+=dz/L*totalDrift;
    }
    const recovering=recoveryBlend>.001;
    player._noSlideRun=!P.walking&&!recovering&&shotTail.sweepCur>0.01;
    player.shotRecovery={active:recovering,direction:-1,speed:recoverySpeed,
      stepLength:shotTail.recoveryStepLength,steps:shotTail.recoverySteps,
      distance:shotTail.recoveryTraveled,blend:recoveryBlend};
    if(P.walking){
      /* 走路统一走 poseRunCycle —— 它才是"全项目唯一的一套跑动姿势"(motion.js)。
         这里原本是另抄的一条正弦:步频写死 dt*9(和真实位移脱钩,脚在地上滑)、
         shoes 恒为 0(一双完全不动的脚 = 僵)、身体高度压根没设(平移滑过去 = 飘)。
         NPC 早就走 poseRunCycle 了,所以电脑反而比主角自然。现在两边同源。 */
      const spd=typeof updWalkSpeed==="function"?updWalkSpeed(dt):0;
      P.walkRig=P.walkRig||{phase:0,idleT:0,lean:0};
      /* 先清理默认手部几何，再让 T台 run clip 最后写入上肢四元数；否则
         poseHandJoints 会把 T台手腕重新改成站姿，表现为跑动时手掌丢失/朝地。 */
      if(typeof poseHandJoints==="function")poseHandJoints(player,shotCurves(0));
      if(typeof poseRunCycle==="function")poseRunCycle(player,P.walkRig,spd,dt,{sway:true,decel:typeof currentWalkDecel==="function"?currentWalkDecel():0});
      player.g.position.y+=P.jump;
      if(typeof regroundRunPose==="function")regroundRunPose(player);
      // 最后几步仍保持步态，但接球手势提前覆盖上肢，形成“转身收步同时迎球”。
      if(catchState&&catchState.active)poseCatchHands(player,catchState,dt);
      /* 从球架取球时,用伸手姿势盖掉编排好的接球手型 —— poseCatchHands 播的是
         固定的迎球动画,不朝球架伸,于是"身体转过去了、手还垂着",看起来仍然像
         球自己飞过来。reach 归零后这一行什么都不写,投篮帧逐位不受影响。 */
      if(G.pickupReach>0&&typeof applyRackReachPose==="function")
        applyRackReachPose(player,G.pickupReach,Math.sign(G.pickupTurn||1));
    }else{
      /* 站定:清掉步态专属量并重新采样速度,否则人会一直歪着、
         下次起步第一帧还会把瞬移当成高速。 */
      if(typeof resetWalkSpeed==="function")resetWalkSpeed();
      if(P.walkRig)P.walkRig.phase=0;
      const gamePoseY=poseGuy(player,c,lk,landingImpact);
      const gameRootLean=player.g&&player.g.rotation?player.g.rotation.x:0;
      const gameFootY=(poseFootBottomY(player.legs[0].rotation.x+gameRootLean,player.knees[0].rotation.x,player.ankles[0].rotation.x)+
        poseFootBottomY(player.legs[1].rotation.x+gameRootLean,player.knees[1].rotation.x,player.ankles[1].rotation.x))*.5;
      player.g.position.y=gamePoseY+P.jump;
      /* 出手跟随要 0.725 秒，而 Rack Rush 后几关出手 60ms 后就开始传球，两者必然重叠。
         这里必须叠加而不是二选一：先让跟随继续写它的收手姿势，poseCatchHands 再用
         blendNodeQuat 从"本帧已有姿势"往迎球帧插值(progress 小的时候 k≈0)。
         二选一会把跟随姿势整个丢掉，手从静止姿势直接弹去接球，就是"还没收回手就去接了"。 */
      if(follow.active)applyFollowThroughPose(player,follow);
      /* 出手后余韵叠加(仅在未蓄力/未伸手接球时生效，绝不打断接球或下次蓄力)：
         1) 两臂从身侧自然后摆，前跳的摆幅比原地跳投略大
         2) 落地后半步退回原位时的自然迈步交替腿型 + 脚腕膝盖弹簧双缓冲 */
      const catchBusy=!!(catchState&&catchState.active&&((catchState.progress||0)>.12||catchState.settling))||G.pickupReach>.04;
      if(!G.charging&&!catchBusy&&shotTail.armActive&&player.arms&&player.arms.length>=2){
        const u=clampN(shotTail.armT/Math.max(0.05,shotTail.armDur),0,1);
        const pen=shootingArmSwing(u);
        const penG=guideArmSwing(clampN((u-.08)/.92,0,1));
        const fadeOut=1-ease01(clampN((u-.84)/.16,0,1));
        const swingR=pen*shotTail.armSwing*fadeOut;
        const swingL=penG*shotTail.guideSwing*fadeOut;
        player.shotBalanceSwing=[swingR,swingL];
        // Uncurl the elbows on the way past the hips so it reads as a relaxed swing.
        const relax=ease01(u/.25)*fadeOut;
        player.elbows[0].rotation.x*=1-.78*relax;
        player.elbows[1].rotation.x*=1-.78*relax;
        // Let the release pose soften toward the relaxed arm angle before adding the swing.
        player.arms[0].rotation.x+=(IDLE_ARM_X-player.arms[0].rotation.x)*.64*relax+swingR;
        player.arms[0].rotation.z-=Math.abs(swingR)*0.18+shotTail.armRoll*Math.abs(pen)*fadeOut;
        player.arms[1].rotation.x+=(IDLE_ARM_X-player.arms[1].rotation.x)*.64*relax+swingL;
        player.arms[1].rotation.z+=Math.abs(swingL)*0.16;
        if(player.elbows&&player.elbows.length>=2){
          player.elbows[0].rotation.x+=Math.max(0,swingR)*0.22;
          player.elbows[1].rotation.x+=Math.max(0,swingL)*0.18;
        }
      }
      if(!G.charging&&P.jump<.02&&player.legs&&player.knees&&player.ankles){
        /* 原地投篮落地后的脚腕/膝盖弹性轻弹两下缓冲 */
        if(springBounce>0.008){
          player.legs[0].rotation.x-=springBounce*0.15;
          player.legs[1].rotation.x-=springBounce*0.14;
          player.knees[0].rotation.x+=springBounce*0.32;
          player.knees[1].rotation.x+=springBounce*0.30;
          player.ankles[0].rotation.x-=springBounce*0.16;
          player.ankles[1].rotation.x-=springBounce*0.15;
          player.g.position.y-=springBounce*0.036;
        }
      }
      // 飞行阶段迎球；到手后由同一控制器短暂缓冲到持球帧，禁止一帧换骨架。
      if(catchState&&catchState.active)poseCatchHands(player,catchState,dt);
      /* 从球架取球时,用伸手姿势盖掉编排好的接球手型 —— poseCatchHands 播的是
         固定的迎球动画,不朝球架伸,于是"身体转过去了、手还垂着",看起来仍然像
         球自己飞过来。reach 归零后这一行什么都不写,投篮帧逐位不受影响。 */
      if(G.pickupReach>0&&typeof applyRackReachPose==="function")
        applyRackReachPose(player,G.pickupReach,Math.sign(G.pickupTurn||1));
      /* T台版只覆盖非接球阶段的上肢最终写入；接球优先级更高，避免球还没
         到手时 shot_cycle 把迎球手型抢回去。腿、躯干、球和所有状态仍由游戏链控制。 */
      if(!(catchState&&catchState.active)&&tstageShotPhase!=null&&typeof applyTstageShotCyclePose==="function")
        applyTstageShotCyclePose(player,tstageShotPhase);
      if(releaseFeetPhase&&typeof applyReleaseFeetPose==="function"){
        releaseFeetPhase.ground=1-clampN(P.jump/RELEASE_FEET_GROUND_BAND,0,1);
        applyReleaseFeetPose(player,releaseFeetPhase,gameFootY);
      }
      if(recovering&&typeof poseRunCycle==="function"){
        poseRunCycle(player,shotTail.recoveryRig,-recoverySpeed,dt,{
          arms:false,hands:false,secondary:false,resetHead:false,sway:false,
          stepLength:shotTail.recoveryStepLength,poseBlend:recoveryBlend
        });
        if(typeof regroundRunPose==="function")regroundRunPose(player);
      }
    }
    /* 放松/反应动作层(gameplay/reaction.js):只在完全站定、没有任何出手/接球/跟随动作时写头和手臂。
       出手帧(c 非零)走 decay 分支快速回正,不会渗进 check.js 锁定的球心位置。 */
    if(global.AIBAReaction){
      const fpView=typeof CAM!=="undefined"&&CAM.mode===0;
      const calm=!P.walking&&(c.dip||0)+(c.lift||0)+(c.jmp||0)+(c.over||0)<.02&&P.jump<.01&&
        !follow.active&&!(catchState&&catchState.active&&((catchState.progress||0)>.04||catchState.settling))&&!releaseFeetPhase&&!(G.pickupReach>.02)&&!G.charging;
      global.AIBAReaction.apply(player,dt,fpView||P.walking?"off":(calm?"on":"decay"),!!G.canShoot);
    }
    // 球挂在投篮手 handRig 上，伸肘与压腕期间连续随手，真正 release 后才隐藏/脱离。
    if(!ballAttached)poseBallPos(pBall.position,c,style);
    // 先完成真实球员姿势，再把同一组肩肘腕与手指结果镜像给第一人称。
    animFpRig();
    if(pendingRelease&&followAge>=BALL_RELEASE_AT)completePendingRelease();
  }

  /* ================= releaseShot V2：晚释放与满条力度 ================= */
  const chainedReleaseShot=global.releaseShot; // 可能已被 gear.js 包装,保持链
  function completePendingRelease(){
    if(!pendingRelease)return false;
    const p=pendingRelease;pendingRelease=null;
    if(player&&player.g)player.g.updateMatrixWorld(true);
    if(typeof hands!=="undefined"&&hands)hands.updateMatrixWorld(true);
    return chainedReleaseShot.call(p.ctx,p.power,p.shot,p.automatic,p.meterPower);
  }
  function releaseShotV2(power,shot,automatic=false){
    if(!on)return chainedReleaseShot.apply(this,arguments);
    if(pendingRelease)return false;
    markShotCycleReleased();
    markReleaseFeetReleased();
    captureReleasePose(player);
    captureReleaseCurve();
    beginFollow();
    const ideal=weatherAdjustedIdeal(shot,true);
    /* 必须在 releasePower 扣力度之前把 late 记下来。扣完之后的 power 拿去算的
       err 符号已经不可信了(晚出手也可能被扣成 err<0，看着像蓄力不够)，
       下游(绝杀模式失手诊断)要靠这个原始信号才能分清"没蓄够"和"蓄太久"。 */
    G.lastShotFollowForce=clampN((shot&&shot.super?1.15:(shot&&shot.deep!=null?1.08:1))+
      (shot&&shot.money?.025:0),.86,1.18);
    G.lastReleaseLate=AIBAShotPhysics.lastLate?AIBAShotPhysics.lastLate():0;
    const adj=AIBAShotPhysics.releasePower(power,ideal); // 下落中出手→明显偏短
    pendingRelease={ctx:this,power:adj,shot,automatic,meterPower:power};
    G.canShoot=false;
    return true;
  }

  /* ================= updBalls V2：实体篮板(线段穿越) ================= */
  const MOTION_BALL_RADIUS=.16;
  const origUpdBalls=global.updBalls;
  function boardHit(px,py,pz,qx,qy,qz){
    // 球是有体积的：球心还没到板面，但球壳已经擦到板时也要算碰撞。
    const face=BOARD_Z+MOTION_BALL_RADIUS;
    if(!(pz>face&&qz<=face))return null;
    const k=(pz-face)/Math.max(1e-6,pz-qz);
    const hx=px+(qx-px)*k,hy=py+(qy-py)*k;
    if(Math.abs(hx)>BOARD_HALF_W+MOTION_BALL_RADIUS||hy<BOARD_Y_MIN-MOTION_BALL_RADIUS||hy>BOARD_Y_MAX+MOTION_BALL_RADIUS)return null;
    return {x:hx,y:hy};
  }
  function updBallsV2(dt){
    if(!on){origUpdBalls(dt);return;}
    const prev=[];
    for(const b of balls){
      if((b.phase==="fly"||b.phase==="free"||b.phase==="fall")&&b.mesh.position.z>-9.4)
        prev.push([b,b.mesh.position.x,b.mesh.position.y,b.mesh.position.z]);
    }
    origUpdBalls(dt);
    for(const [b,px,py,pz] of prev){
      if(!balls.includes(b))continue;
      const p=b.mesh.position;
      const hit=(b.phase==="fly"||b.phase==="free"||b.phase==="fall")&&boardHit(px,py,pz,p.x,p.y,p.z);
      if(!hit)continue;
      if(b.phase==="fly"){
        // 飞行段撞板:结算为投失并从板面弹回
        const t=Math.min(b.t,b.tf);
        const vy=b.v0.y-9.8*t;
        b.phase="free";
        b.vel.set(b.v0.x*0.4,vy*0.5,Math.abs(b.v0.z)*BOUNCE_K);
        if(b.opp)triggerStreetCrowdReaction("oppMiss",0);
        else if(!b.silent){missBall();toast("🧱 篮板拒绝!","#ff8d7a");}
      }else{
        b.vel.z=Math.abs(b.vel.z)*BOUNCE_K;
        b.vel.x*=0.8;
      }
      p.set(hit.x,hit.y,BOARD_Z+MOTION_BALL_RADIUS+0.02);
      if(typeof playerRimHaptic==="function")playerRimHaptic(b);
      sBoard();
    }
  }

  /* ================= 开关 / 兜底恢复 ================= */
  function installMotionHooks(){
    global.updPose=updPoseV2;
    global.releaseShot=releaseShotV2;
    global.updBalls=updBallsV2;
  }
  function restoreLegacyMotion(){
    if(pendingRelease)completePendingRelease();
    setFpRigVisible(false);
    restoreFpBall();
    detachBall();
    global.updPose=origUpdPose;
    global.releaseShot=chainedReleaseShot;
    global.updBalls=origUpdBalls;
    if(global.AIBAShotPhysics)AIBAShotPhysics.reset();
    followAge=0;followActive=false;pendingRelease=null;
    if(typeof player!=="undefined"&&player){
      player.shotDrive=null;
      player.shotBalanceSwing=null;
    }
    resetShotTail();
    resetShotCycle();
  }
  function apply(){
    if(on){
      buildFpRig();mountFpBall();setFpRigVisible(typeof CAM!=="undefined"&&CAM.mode===0&&hands.visible);attachBall();
      installMotionHooks();
    }else restoreLegacyMotion();
  }
  function setEnabled(v){
    on=!!v;save();apply();
    if(typeof global.toast==="function")global.toast(on?"已启用新版投篮动作":"已恢复经典投篮动作(兜底)",on?"#7CFC6B":"#ffd23f");
  }
  function toggleMarkup(){
    return `<div class="motionToggle"><span><small>SHOT MOTION</small><b>投篮动作引擎</b><em>新版:球贴手+手腕出手+顶点即落+实体篮板;出问题可随时切回经典兜底。</em></span>
      <button type="button" onclick="AIBAMotionToggle()">${on?"V2 新版 · 点击切回经典":"经典兜底 · 点击启用新版"}</button></div>`;
  }
  function toggle(){
    setEnabled(!on);
    const el=document.querySelector(".motionToggle");
    if(el)el.outerHTML=toggleMarkup();
  }

  global.AIBAMotionToggle=toggle;
  global.AIBAShotMotion=Object.freeze({
    applyFollowThroughPose,
    resetShotCycle,
    waitingForBalance(){return on&&shotTail.active&&shotTailSequence===G.seq;},
    // 姿势在 updPose 之后被改写时(例如绝杀庆祝)，用它把第一人称镜像重新对齐
    syncFp(){if(fpRig)syncFpRigFromPlayer();},
    /* 出手跟随的收手进度：0 = 还在伸展/定格，1 = 已交还(或没有跟随)。
       模式层想在出手后接自己的定格姿势时，按它渐入，别在跟随中途硬切。 */
    followRecover(){
      if(!followActive)return 1;
      return followRecovery();
    },
    captureShotPose:o=>typeof captureShotPose==="function"?captureShotPose(o):null
  });
    global.AIBAMotion={
    enabled:()=>on,
    setEnabled,toggleMarkup,restoreLegacy:restoreLegacyMotion,
    stats:()=>({on,ballAttached,fpRig:!!fpRig,followAge:+followAge.toFixed(2),followActive,pendingRelease:!!pendingRelease,
      extensionProgress:clampN(followAge/BALL_RELEASE_AT,0,1),timeAfterRelease:Math.max(0,followAge-BALL_RELEASE_AT),
      shotAnimation:typeof getShotAnimationMode==="function"?getShotAnimationMode():"game",
      shotCycleActive,shotCycleTime:+shotCycleClock.toFixed(2),releaseFeetActive,releaseFeetAirborne,
      releaseFeetKickTime:+releaseFeetAirClock.toFixed(2),
      shotRecovery:{active:shotTail.recovering,landed:shotTail.landed,landAge:+shotTail.landAge.toFixed(3),
        hasSweep:shotTail.hasSweep,sweepDistance:+shotTail.sweepDist.toFixed(3),
        distance:+shotTail.recoveryDistance.toFixed(3),traveled:+shotTail.recoveryTraveled.toFixed(3),
        offset:+shotTail.sweepCur.toFixed(3),speed:+shotTail.recoverySpeed.toFixed(3),
        duration:+shotTail.recoveryDuration.toFixed(3),blend:+shotTail.recoveryBlend.toFixed(3),
        steps:shotTail.recoverySteps,stepLength:+shotTail.recoveryStepLength.toFixed(3)}})
  };
  apply();
})(window);
