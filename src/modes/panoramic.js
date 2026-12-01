/* ---------------- 全景投篮模式 (Panoramic Gimbal Shooting Mode) ----------------
   硬件场景：手机夹在水平单轴自动跟踪云台上，玩家绕着云台走动，云台水平转动跟踪玩家。
   3D 映射：「手机转动，场景不动」—— 球场、篮筐、大海与远山固定在世界坐标中，
   手机水平偏航角 Δθ（经旋转矩阵无万向锁投影 + 解缠绕 + 空间倍率）映射为球员沿 NBA 三分弧线
   (R = 7.95m, 侧边限位 |x| <= 7.22m) 环绕篮筐的站位与相机视角，随时随地各角度出手。
   默认隐藏底部模拟滑块，仅在「游戏设置 -> 全景模拟滑块」打开后显示。 */
(function(global){
  "use strict";

  const runtime=global.AIBA&&global.AIBA.runtime,ctx=runtime&&runtime.service("legacy");
  if(!runtime||!ctx)throw new Error("Panoramic mode requires AIBA runtime legacy adapter");
  const {
    $,G,PAUSE,VISION,HOOP,scene,balls,P,rig,V3,ensureAudio,enterArenaAudio,leaveArenaAudio,hidePanel,music,
    resetProgressiveSceneForRun,resetRackBalls,faceTo,glideTo,shotEye,applyCamMode,readyBall,toast
  }=ctx;

  const DEG2RAD=Math.PI/180,RAD2DEG=180/Math.PI;
  const ARC_RADIUS=7.95;          // 与 RACKS[2] 弧顶 (0, 0, -0.05) 到 HOOP (0, 3.05, -8) 完全一致
  const MAX_ARC_DEG=80;           // 左/右底角限位 ±80°
  const MAX_ARC_RAD=MAX_ARC_DEG*DEG2RAD;
  const MAX_ANGULAR_SPEED=72*DEG2RAD; // 最大环绕角速度 72°/s（约 3.8~4.2 m/s 自然小跑，不瞬移不鬼畜）
  const DEADZONE_RAD=1.2*DEG2RAD; // 1.2° 静止死区，过滤云台轻微电机抖动
  const GESTURE_SETTLE_SECONDS=.16;
  const GAIN_OPTIONS=[1.0,1.5,2.0];
  const GAIN_LS_KEY="aiba_pano_gain_v1";
  const DIR_LS_KEY="aiba_pano_dir_v1";

  const ST={
    active:false,
    sensorBound:false,
    sensorActive:false,
    permissionState:"unknown", // "unknown" | "prompt" | "granted" | "denied"
    hasHeading:false,
    lastRawHeading:0,
    unwrappedHeading:0,
    zeroHeading:0,
    gain:loadGain(),
    dirSign:loadDirSign(), // 1 = 标准跟踪云台（面向手机向左走 -> 顺时针转 -> 去左底角负角度）；-1 = 反向
    // 角度（弧度）：0 = 弧顶，负值 = 左侧，正值 = 右侧
    targetAngle:0,
    currentAngle:0,
    simAngleRad:0,
    simActive:false,
    stillTime:0,
    awaitingPass:false,
    lastGuide:null,
    makes:0,
    attempts:0,
    bestStreak:0,
    hudEl:null,
    lastHudAngleDeg:null,
    lastHudZone:"",
    lastHudLock:null
  };

  function loadGain(){
    try{
      const v=parseFloat(localStorage.getItem(GAIN_LS_KEY));
      if(GAIN_OPTIONS.includes(v))return v;
    }catch(e){}
    return 1.5;
  }
  function saveGain(){
    try{localStorage.setItem(GAIN_LS_KEY,String(ST.gain));}catch(e){}
  }
  function loadDirSign(){
    try{
      const v=parseInt(localStorage.getItem(DIR_LS_KEY),10);
      if(v===1||v===-1)return v;
    }catch(e){}
    return 1;
  }
  function saveDirSign(){
    try{localStorage.setItem(DIR_LS_KEY,String(ST.dirSign));}catch(e){}
  }
  // 物理映射：玩家面向云台手机向左走（去左底角 θ<0）时，云台顺时针跟踪，指南针方位角 h 增大（Δh>0），
  // 故标准跟踪云台需取负号 -(Δh)；如特殊装机方式需镜像，可通过 HUD「反向」切换 dirSign。
  function headingToTargetAngle(){
    return clamp(-(ST.unwrappedHeading-ST.zeroHeading)*ST.gain*ST.dirSign,-MAX_ARC_RAD,MAX_ARC_RAD);
  }
  function clamp(v,lo,hi){return v<lo?lo:(v>hi?hi:v);}
  function wrapPi(a){
    const tau=Math.PI*2;
    return ((a+Math.PI)%tau+tau)%tau-Math.PI;
  }

  /* ---------- 无万向锁水平偏航角提取（W3C DeviceOrientation 旋转矩阵投影） ----------
     单轴云台把手机立在约 65°~95° 俯仰角，直接读 alpha 在 beta≈90° 处容易发生欧拉角跳变。
     这里用标准 Z-X'-Y'' 旋转矩阵将机身背面方向 (0, 0, -1) 投影到地球 ENU 水平面，
     计算水平方位角 atan2(vx, vy)，彻底消除万向锁；平放时退回到机身上方向 (0, 1, 0) 投影；
     若无欧拉角则兜底读取 iOS webkitCompassHeading。 */
  function extractHorizontalHeading(e){
    if(e&&e.alpha!=null&&e.beta!=null&&e.gamma!=null){
      const a=e.alpha*DEG2RAD,b=e.beta*DEG2RAD,g=e.gamma*DEG2RAD;
      const ca=Math.cos(a),sa=Math.sin(a);
      const cb=Math.cos(b),sb=Math.sin(b);
      const cg=Math.cos(g),sg=Math.sin(g);
      // 机身 -Z (摄像头朝向) 映射到 ENU (East=x, North=y)
      let vx=-ca*sg-sa*sb*cg;
      let vy=-sa*sg+ca*sb*cg;
      const lenSq=vx*vx+vy*vy;
      if(lenSq<0.04){
        // 手机近乎平放：改用机身 +Y 轴投影
        vx=-sa*cb;
        vy=ca*cb;
      }
      if(vx*vx+vy*vy>1e-5){
        return Math.atan2(vx,vy); // 顺时针增大（与指南针方位角一致）
      }
    }
    if(e&&typeof e.webkitCompassHeading==="number"&&Number.isFinite(e.webkitCompassHeading)){
      return e.webkitCompassHeading*DEG2RAD;
    }
    return null;
  }

  function onDeviceOrientation(e){
    if(!ST.active)return;
    const h=extractHorizontalHeading(e);
    if(h===null)return;
    ST.sensorActive=true;
    ST.permissionState="granted";
    if(!ST.hasHeading){
      ST.hasHeading=true;
      ST.lastRawHeading=h;
      ST.unwrappedHeading=h;
      ST.zeroHeading=h;
      updatePermChip();
      return;
    }
    const delta=wrapPi(h-ST.lastRawHeading);
    ST.lastRawHeading=h;
    ST.unwrappedHeading+=delta;
    if(ST.simActive)return;
    if(isShotLocked())return;
    const clamped=headingToTargetAngle();
    if(Math.abs(clamped-ST.targetAngle)>DEADZONE_RAD){
      ST.targetAngle=clamped;
    }
  }

  function bindSensor(){
    if(ST.sensorBound)return;
    ST.sensorBound=true;
    global.addEventListener("deviceorientation",onDeviceOrientation,true);
  }
  function unbindSensor(){
    if(!ST.sensorBound)return;
    ST.sensorBound=false;
    global.removeEventListener("deviceorientation",onDeviceOrientation,true);
  }

  function needsIOSPermission(){
    return typeof DeviceOrientationEvent!=="undefined"&&typeof DeviceOrientationEvent.requestPermission==="function";
  }

  function requestOrientationPermission(){
    if(!needsIOSPermission()){
      ST.permissionState="granted";
      updatePermChip();
      return Promise.resolve("granted");
    }
    try{
      return DeviceOrientationEvent.requestPermission().then(res=>{
        ST.permissionState=res==="granted"?"granted":"denied";
        if(ST.permissionState==="granted"){
          bindSensor();
          ST.hasHeading=false;
          if(ST.active)toast("云台方向感应已开启 · 绕着云台走动即可换位","#7ee7ff");
        }else if(ST.active){
          toast("未授予方向权限 · 可在设置中开启「全景模拟滑块」体验","#ffd23f");
        }
        updatePermChip();
        return ST.permissionState;
      }).catch(()=>{
        ST.permissionState="prompt";
        updatePermChip();
        return "prompt";
      });
    }catch(e){
      ST.permissionState="prompt";
      updatePermChip();
      return Promise.resolve("prompt");
    }
  }

  /* ---------- 3D 弧线坐标映射（球场与篮筐保持绝对静止） ---------- */
  function arcPosForAngle(theta,out){
    const v=out||V3(0,0,0);
    const rawX=HOOP.x+Math.sin(theta)*ARC_RADIUS;
    const rawZ=HOOP.z+Math.cos(theta)*ARC_RADIUS;
    // 贴合 NBA 三分线：边线处收窄在 |x| <= 7.22m（与 RACKS[0]/[4] 底角一致）
    const x=clamp(rawX,-7.22,7.22);
    const z=Math.max(HOOP.z+1.45,rawZ);
    v.set(x,0,z);
    return v;
  }

  function zoneNameForDeg(deg){
    if(deg<=-58)return "左底角";
    if(deg<=-20)return "左侧 45°";
    if(deg<20)return "弧顶";
    if(deg<58)return "右侧 45°";
    return "右底角";
  }

  function isShotLocked(){
    if(G.charging)return true;
    if(global.AIBAShotPhysics&&typeof global.AIBAShotPhysics.isAirborne==="function"&&global.AIBAShotPhysics.isAirborne())return true;
    if(global.AIBAShotMotion&&typeof global.AIBAShotMotion.waitingForBalance==="function"&&global.AIBAShotMotion.waitingForBalance())return true;
    return false;
  }

  function sliderEnabledInSettings(){
    try{
      return !!(global.AIBAPerfSettings&&global.AIBAPerfSettings.get&&global.AIBAPerfSettings.get().panoSlider);
    }catch(e){return false;}
  }

  /* ---------- HUD 构建与同步 ---------- */
  function stopEvent(e){
    if(e&&e.stopPropagation)e.stopPropagation();
  }

  function ensureHud(){
    if(ST.hudEl)return ST.hudEl;
    const el=document.createElement("div");
    el.id="panoHud";
    el.innerHTML=`
      <div class="panoTopBar">
        <div class="panoCompass">
          <div class="panoArcTrack" aria-hidden="true"><i id="panoArcDot"></i></div>
          <div class="panoMeta">
            <b id="panoZone">弧顶</b>
            <span id="panoDeg">0°</span>
            <em id="panoLockTag">锁定出手</em>
          </div>
        </div>
        <div class="panoActions">
          <button id="panoPermBtn" class="panoChip accent" type="button">开启感应</button>
          <button id="panoCalBtn" class="panoChip" type="button">校准起点</button>
          <button id="panoDirBtn" class="panoChip" type="button">正向</button>
          <button id="panoGainBtn" class="panoChip" type="button">1.5×</button>
        </div>
      </div>
      <div id="panoSimWrap" class="panoSimWrap" style="display:none">
        <div class="panoSimHead">
          <span>云台模拟角度</span>
          <b id="panoSimVal">0° · 弧顶</b>
        </div>
        <input id="panoSimSlider" type="range" min="${-MAX_ARC_DEG}" max="${MAX_ARC_DEG}" step="1" value="0" aria-label="全景模拟角度滑块">
        <div class="panoSimPresets">
          <button type="button" data-deg="-76">左底角</button>
          <button type="button" data-deg="-45">左45°</button>
          <button type="button" data-deg="0">弧顶</button>
          <button type="button" data-deg="45">右45°</button>
          <button type="button" data-deg="76">右底角</button>
        </div>
      </div>
    `;
    ["pointerdown","pointerup","touchstart","touchend","mousedown","click"].forEach(type=>{
      el.addEventListener(type,stopEvent,{passive:true});
    });
    document.body.appendChild(el);
    ST.hudEl=el;

    const permBtn=el.querySelector("#panoPermBtn");
    const calBtn=el.querySelector("#panoCalBtn");
    const dirBtn=el.querySelector("#panoDirBtn");
    const gainBtn=el.querySelector("#panoGainBtn");
    const slider=el.querySelector("#panoSimSlider");

    if(permBtn)permBtn.addEventListener("click",e=>{e.stopPropagation();requestOrientationPermission();});
    if(calBtn)calBtn.addEventListener("click",e=>{e.stopPropagation();calibrateOrigin();});
    if(dirBtn)dirBtn.addEventListener("click",e=>{e.stopPropagation();toggleDirSign();});
    if(gainBtn)gainBtn.addEventListener("click",e=>{e.stopPropagation();cycleGain();});
    if(slider){
      slider.addEventListener("input",e=>{
        const deg=clamp(Number(e.target.value)||0,-MAX_ARC_DEG,MAX_ARC_DEG);
        setSimAngleDeg(deg);
      });
    }
    el.querySelectorAll(".panoSimPresets button").forEach(btn=>{
      btn.addEventListener("click",e=>{
        e.stopPropagation();
        const deg=clamp(Number(btn.getAttribute("data-deg"))||0,-MAX_ARC_DEG,MAX_ARC_DEG);
        setSimAngleDeg(deg);
      });
    });
    return el;
  }

  function updatePermChip(){
    const el=ST.hudEl;if(!el)return;
    const btn=el.querySelector("#panoPermBtn");
    if(!btn)return;
    const show=needsIOSPermission()&&ST.permissionState!=="granted"&&!ST.sensorActive;
    btn.style.display=show?"inline-flex":"none";
  }

  function updateGainChip(){
    const el=ST.hudEl;if(!el)return;
    const btn=el.querySelector("#panoGainBtn");
    if(btn)btn.textContent=ST.gain.toFixed(ST.gain%1?1:0)+"×";
    const dBtn=el.querySelector("#panoDirBtn");
    if(dBtn)dBtn.textContent=ST.dirSign>0?"云台正向":"反向";
  }
  function toggleDirSign(){
    ST.dirSign=ST.dirSign>0?-1:1;
    saveDirSign();
    updateGainChip();
    toast(ST.dirSign>0?"已切换：云台正向（向左走→左底角）":"已切换：反向（镜像方向）","#7ee7ff");
  }

  function syncSliderVisibility(){
    const el=ST.hudEl;if(!el)return;
    const wrap=el.querySelector("#panoSimWrap");
    if(!wrap)return;
    const show=ST.active&&sliderEnabledInSettings();
    wrap.style.display=show?"block":"none";
    if(!show&&ST.simActive){
      ST.simActive=false;
    }
  }

  function setSimAngleDeg(deg){
    const d=clamp(Number(deg)||0,-MAX_ARC_DEG,MAX_ARC_DEG);
    ST.simActive=true;
    ST.simAngleRad=d*DEG2RAD;
    if(!isShotLocked())ST.targetAngle=ST.simAngleRad;
    const el=ST.hudEl;
    if(el){
      const sl=el.querySelector("#panoSimSlider");
      if(sl&&Number(sl.value)!==Math.round(d))sl.value=String(Math.round(d));
      const val=el.querySelector("#panoSimVal");
      if(val)val.textContent=(d>0?"+":"")+Math.round(d)+"° · "+zoneNameForDeg(d);
    }
  }

  function calibrateOrigin(){
    ST.zeroHeading=ST.unwrappedHeading;
    ST.simActive=false;
    ST.simAngleRad=0;
    ST.targetAngle=0;
    const el=ST.hudEl;
    if(el){
      const sl=el.querySelector("#panoSimSlider");if(sl)sl.value="0";
      const val=el.querySelector("#panoSimVal");if(val)val.textContent="0° · 弧顶";
    }
    toast("已校准起点 · 当前方向设为弧顶 0°","#7ee7ff");
  }

  function cycleGain(){
    const idx=GAIN_OPTIONS.indexOf(ST.gain);
    ST.gain=GAIN_OPTIONS[(idx+1)%GAIN_OPTIONS.length];
    saveGain();
    updateGainChip();
    toast("空间走位倍率 "+ST.gain+"×（真实转 "+(Math.round(80/ST.gain))+"° 可到底角）","#ffd23f");
  }

  function updateScoreHud(){
    const pct=ST.attempts?Math.round((ST.makes/ST.attempts)*100):0;
    const sc=$("scoreNum");if(sc)sc.textContent=String(ST.makes);
    const tm=$("hudTimer");if(tm){tm.style.display="block";tm.textContent=ST.attempts?(ST.makes+"/"+ST.attempts+" · "+pct+"%"):"全景自由投";tm.className="";}
    const rd=$("hudRound");if(rd)rd.innerHTML="全景投篮<br><span style='color:#7ee7ff'></span>";
    ST.lastGuide=null;
    syncControlGuide();
  }

  function motionControlSelected(){
    return VISION.enabled||VISION.desired||VISION.loading||visionPreferenceQueued;
  }

  function visionStationary(){
    return ST.active&&G.state==="panoramic"&&G.running&&!PAUSE.on&&!G.moving&&
      !P.walking&&ST.stillTime>=GESTURE_SETTLE_SECONDS;
  }

  function waitingForCall(){
    return ST.active&&G.state==="panoramic"&&ST.awaitingPass&&motionControlSelected();
  }

  function syncControlGuide(){
    let label="云台环绕 · 场景固定";
    if(motionControlSelected()){
      if(ST.awaitingPass)label=VISION.enabled?"停稳 · 单手举到脸侧要球":"正在启动体感";
      else if(ctx.getPassing()||G.passCatch?.active)label="接球中";
      else if(G.canShoot&&!G.charging)label="停稳 · 双手合到腰前蓄力";
    }
    if(ST.lastGuide===label)return;
    ST.lastGuide=label;
    const guide=$("hudRound")?.querySelector("span");
    if(guide)guide.textContent=label;
  }

  function serveNextBall(){
    ST.awaitingPass=false;
    readyBall();
    syncControlGuide();
  }

  function queueNextBall(){
    if(!ST.active||G.state!=="panoramic")return;
    ST.awaitingPass=true;
    if(!motionControlSelected()&&!PAUSE.on)serveNextBall();
    else syncControlGuide();
  }

  function requestPass(){
    if(!waitingForCall()||!visionStationary()||!VISION.enabled||VISION.orientationBlocked)return false;
    serveNextBall();
    return true;
  }

  function syncAngleHud(force){
    const el=ST.hudEl;if(!el)return;
    const deg=Math.round(ST.currentAngle*RAD2DEG);
    const zone=zoneNameForDeg(deg);
    const locked=isShotLocked();
    if(!force&&deg===ST.lastHudAngleDeg&&zone===ST.lastHudZone&&locked===ST.lastHudLock)return;
    ST.lastHudAngleDeg=deg;ST.lastHudZone=zone;ST.lastHudLock=locked;
    const zEl=el.querySelector("#panoZone");if(zEl)zEl.textContent=zone;
    const dEl=el.querySelector("#panoDeg");if(dEl)dEl.textContent=(deg>0?"+":"")+deg+"°";
    const dot=el.querySelector("#panoArcDot");
    if(dot){
      const ratio=clamp(ST.currentAngle/MAX_ARC_RAD,-1,1);
      dot.style.left=(50+ratio*44)+"%";
    }
    const lk=el.querySelector("#panoLockTag");
    if(lk)lk.classList.toggle("on",locked);
    const rn=$("hudRackName");
    if(rn)rn.textContent="🧭 "+zone+" ("+(deg>0?"+":"")+deg+"°)";
  }

  /* ---------- 模式生命周期 ---------- */
  function panoramicShot(){
    return {
      rack:null,deep:null,super:false,money:false,
      val:3,ball:(G.shotIdx||0)%5,
      p:P.pos.clone(),
      pano:true
    };
  }

  function startPanoramic(){
    if(global.ensurePlayerShoeKit)global.ensurePlayerShoeKit();
    ensureAudio(false);hidePanel();music(false);enterArenaAudio(.72);resetProgressiveSceneForRun();

    G.mode="panoramic";
    G.practice=false;
    G.seq=[panoramicShot()];
    G.shotIdx=0;G.shots=[];G.score=0;G.streak=0;G.missRun=0;
    G.timer=0;G.running=true;G.buzzed=false;
    G.canShoot=false;G.charging=false;G.blindToasted=false;G.cutQ=[];
    G.passCatch=null;
    G.stats={best:0,moneyM:0,moneyT:0,deepM:0,deepT:0};

    balls.slice().forEach(ball=>{scene.remove(ball.mesh);scene.remove(ball.blob);});balls.length=0;
    resetRackBalls();

    ST.active=true;
    ST.hasHeading=false;
    ST.sensorActive=false;
    ST.targetAngle=0;
    ST.currentAngle=0;
    ST.simAngleRad=0;
    ST.simActive=false;
    ST.awaitingPass=false;
    ST.stillTime=0;
    ST.makes=0;ST.attempts=0;ST.bestStreak=0;
    ST.lastHudAngleDeg=null;ST.lastHudZone="";ST.lastHudLock=null;

    const startPos=arcPosForAngle(0);
    P.pos.copy(startPos);P.face=faceTo(startPos,HOOP);P.walking=false;P.walkT=0;P.jump=0;P.eyeDip=0;

    // 隐藏常规倾斜条，避免云台旋转被当成左右倾斜误差
    const tw=$("tiltWrap");if(tw)tw.style.display="none";
    $("hud").dataset.mode="panoramic";
    $("hudStreak").style.display="none";
    $("hudTarget").textContent="";
    $("hud").style.display="block";
    updateScoreHud();

    const hud=ensureHud();
    hud.style.display="block";
    const sl=hud.querySelector("#panoSimSlider");if(sl)sl.value="0";
    const sv=hud.querySelector("#panoSimVal");if(sv)sv.textContent="0° · 弧顶";
    updateGainChip();
    updatePermChip();
    syncSliderVisibility();
    syncAngleHud(true);

    bindSensor();
    if(needsIOSPermission()&&ST.permissionState==="unknown"){
      requestOrientationPermission();
    }

    G.state="cinematic";
    rig.pos.set(0,8.2,7.5);rig.look.copy(HOOP);
    const enterLive=()=>{
      if(!ST.active)return;
      G.state="panoramic";
      applyCamMode();
      if(document.documentElement.dataset.visionControl!=="error")restoreVisionControlPreference();
      queueNextBall();
      toast(waitingForCall()?"自由走位 · 停稳后单手举到脸侧要球":"全景投篮 · 绕云台走动即可环绕三分线出手","#7ee7ff");
    };
    const introEnd=V3(startPos.x,2.55,startPos.z+4.4);
    glideTo(introEnd,HOOP.clone().add(V3(0,-0.25,0)),0.95,enterLive);
  }

  function updatePanoramic(dt){
    if(!ST.active||G.state!=="panoramic"||PAUSE.on)return;
    const step=Math.min(0.05,Math.max(0,Number(dt)||0));
    const locked=isShotLocked();

    // 若之前在出手期被锁定，落地恢复后同步到最新云台/滑块角度
    if(!locked){
      if(ST.simActive){
        ST.targetAngle=ST.simAngleRad;
      }else if(ST.hasHeading){
        const rel=headingToTargetAngle();
        if(Math.abs(rel-ST.targetAngle)>DEADZONE_RAD)ST.targetAngle=rel;
      }
    }

    const diff=ST.targetAngle-ST.currentAngle;
    if(!locked&&Math.abs(diff)>0.0008){
      const rawStep=diff*(1-Math.exp(-step*5.8));
      const maxStep=MAX_ANGULAR_SPEED*step;
      const moveStep=clamp(rawStep,-maxStep,maxStep);
      ST.currentAngle+=moveStep;
      arcPosForAngle(ST.currentAngle,P.pos);
      P.face=faceTo(P.pos,HOOP);
      const pass=ctx.getPassing&&ctx.getPassing();
      if(pass&&pass.to){pass.to.set(P.pos.x,pass.to.y,P.pos.z);}
      const speedRad=step>1e-4?Math.abs(moveStep)/step:0;
      if(Math.abs(diff)>0.012&&speedRad>0.08){
        P.walking=true;
        P.walkT=(P.walkT||0)+step*clamp(speedRad*5.2,2.4,6.4);
      }else{
        P.walking=false;
      }
    }else{
      P.walking=false;
      if(!locked){
        arcPosForAngle(ST.currentAngle,P.pos);
        P.face=faceTo(P.pos,HOOP);
      }
    }

    ST.stillTime=P.walking||G.moving?0:Math.min(GESTURE_SETTLE_SECONDS,ST.stillTime+step);
    if(ST.awaitingPass&&!motionControlSelected())serveNextBall();
    syncControlGuide();
    syncAngleHud(false);
  }

  function onShotReleased(){
    if(!ST.active)return;
    ST.attempts++;
    updateScoreHud();
    syncAngleHud(true);
  }

  function onShotResult(made){
    if(!ST.active)return;
    if(made){
      ST.makes++;
      G.score=ST.makes;
      G.streak=(G.streak||0)+1;
      G.missRun=0;
      ST.bestStreak=Math.max(ST.bestStreak,G.streak);
      if(G.streak>=3){
        $("hudStreak").style.display="block";
        $("hudStreak").textContent="🔥 x"+G.streak;
      }
    }else{
      G.streak=0;
      G.missRun=(G.missRun||0)+1;
      $("hudStreak").style.display="none";
    }
    updateScoreHud();
  }

  function exitPanoramic(){
    ST.active=false;
    ST.awaitingPass=false;
    unbindSensor();
    if(ST.hudEl)ST.hudEl.style.display="none";
    P.walking=false;
    G.running=false;G.canShoot=false;
    global.AIBAVisionAim?.updateArc();
  }

  function stats(){
    return {
      active:ST.active,
      makes:ST.makes,
      attempts:ST.attempts,
      angleDeg:Math.round(ST.currentAngle*RAD2DEG),
      zone:zoneNameForDeg(Math.round(ST.currentAngle*RAD2DEG)),
      gain:ST.gain,
      sensorActive:ST.sensorActive,
      sliderVisible:ST.active&&sliderEnabledInSettings()
    };
  }

  const api=Object.freeze({
    startPanoramic,
    updatePanoramic,
    exitPanoramic,
    panoramicShot,
    onShotReleased,
    onShotResult,
    queueNextBall,
    waitingForCall,
    requestPass,
    visionStationary,
    calibrateOrigin,
    cycleGain,
    setSimAngleDeg,
    requestOrientationPermission,
    syncSliderVisibility,
    stats
  });
  Object.assign(global,{
    startPanoramic,
    updatePanoramic,
    exitPanoramic,
    panoramicShot,
    requestPanoramicOrientationPermission:requestOrientationPermission,
    AIBAPanoramic:api
  });
  runtime.register("mode:panoramic",Object.freeze({
    id:"panoramic",
    enter:startPanoramic,
    start:startPanoramic,
    update:updatePanoramic,
    exit:exitPanoramic,
    api
  }));
})(window);
