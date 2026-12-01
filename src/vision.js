/* ---------------- motion-shot controller ---------------- */
const VISION_CONTROL_STORAGE="aiba_shot_control_v1";
const VISION_INFERENCE_MAX_PIXELS=288*512;
function visionPointerCoarse(){
  try{return matchMedia("(pointer:coarse)").matches;}catch(e){return false;}
}
function visionMobileDevice(){
  let mobileUA=false;
  try{mobileUA=/Android|iPhone|iPad|iPod/i.test(navigator.userAgent||"");}catch(e){}
  return visionPointerCoarse()||mobileUA;
}
function visionWantsPortrait(){return visionMobileDevice()&&innerHeight>=innerWidth;}
function visionCaptureConstraints(){
  return {facingMode:{ideal:"user"},width:{ideal:480,max:640},height:{ideal:360,max:480},resizeMode:{ideal:"none"},frameRate:{ideal:18,max:24}};
}
function visionRecordCaptureSettings(stream){
  const track=stream&&stream.getVideoTracks&&stream.getVideoTracks()[0];
  if(!track)return;
  try{if("contentHint" in track)track.contentHint="motion";}catch(e){}
  try{
    const s=track.getSettings?track.getSettings():{};
    document.documentElement.dataset.visionCapture=(s.width||0)+"x"+(s.height||0)+":"+(s.resizeMode||"native");
  }catch(e){}
}
function loadVisionControlPreference(){
  try{
    const v=localStorage.getItem(VISION_CONTROL_STORAGE);
    return (v==="vision"||v==="visionAim")?v:"touch";
  }catch(e){return "touch";}
}
let VISION_CONTROL_PREFERENCE=loadVisionControlPreference();
let visionPreferenceQueued=false;
function saveVisionControlPreference(value){
  VISION_CONTROL_PREFERENCE=(value==="vision"||value==="visionAim")?value:"touch";
  if(typeof VISION!=="undefined")VISION.aimMode=VISION_CONTROL_PREFERENCE==="visionAim";
  try{localStorage.setItem(VISION_CONTROL_STORAGE,VISION_CONTROL_PREFERENCE);}catch(e){}
}
/* 能自动恢复体感的入口状态。原来只认 "diff"(难度选择界面)，
   而绝杀时刻是从主菜单直接进 "lastshot" 的——整个模式永远等不到体感启动。 */
const VISION_AUTO_STATES={diff:true,lastshot:true,panoramic:true};
function visionCanAutoStart(){
  return (VISION_CONTROL_PREFERENCE==="vision"||VISION_CONTROL_PREFERENCE==="visionAim")&&VISION.supported
    &&!VISION.desired&&!VISION.enabled&&!VISION.loading&&!!VISION_AUTO_STATES[G.state];
}
function restoreVisionControlPreference(){
  if(!visionCanAutoStart()||visionPreferenceQueued)return;
  visionPreferenceQueued=true;
  setTimeout(()=>{
    visionPreferenceQueued=false;
    if(visionCanAutoStart())enableVisionControl(null,VISION_CONTROL_PREFERENCE);
  },30);
}
const VISION={
  supported:!!(navigator.mediaDevices&&navigator.mediaDevices.getUserMedia),desired:false,enabled:false,loading:false,liveControl:true,
  aimMode:VISION_CONTROL_PREFERENCE==="visionAim",faceAim:0,
  stream:null,landmarker:null,modelPromise:null,lastPose:null,lastHands:[],lastPoseAt:0,lastHandAt:0,lastDraw:0,lastVideoTime:-1,raf:0,ownsCharge:false,lastSample:null,inferAvg:0,
  machine:{phase:"idle",holdStart:0,pocketPoseAt:0,chargeStart:0,lastSeen:0,cooldownUntil:0,releaseFlashUntil:0,chargeBaseY:0,releaseLineY:.32,power:0,lastPowerAt:0},
  panoramicCall:{start:0,lastPose:0},
  body:{samples:[],startedAt:0,ready:false,noseY:.23,shoulderY:.39,hipY:.66,centerX:.5,shoulderW:.22,bodyH:.27,releaseLineY:.32,hipVisible:false,lastAt:0},
  tracking:{left:null,right:null,prevLeft:null,prevRight:null,lastValidAt:0,lastAnyAt:0},
  dock:{name:"",stance:"",lockedUntil:0},
  /* 折叠态:摄像头照跑、体感照用,只是不显示画面。和"这一局该不该显示预览"
     (visionSyncPreviewVisibility)是两条正交的轴,别合并 —— 否则"玩家想不想看"
     会被"当前状态该不该显示"覆盖掉。 */
  fold:{on:false,forcedBy:"",lastFrameAt:0,stallSince:0},
  readyArea:{x:.5,bottom:1,w:.88,h:.35},releaseLineY:.32,
  frame:{width:0,height:0,aspect:9/16,sourcePortrait:true,displayAspect:9/16,portrait:true,cropPortrait:false,requestedPortrait:false,inferCanvas:null,inferCtx:null,inferWidth:0,inferHeight:0},orientationBlocked:false,
  connections:[[11,12],[11,13],[13,15],[15,17],[15,19],[15,21],[12,14],[14,16],[16,18],[16,20],[16,22],[11,23],[12,24],[23,24]],
  handConnections:[[0,1],[1,2],[2,3],[3,4],[0,5],[5,6],[6,7],[7,8],[5,9],[9,10],[10,11],[11,12],[9,13],[13,14],[14,15],[15,16],[13,17],[17,18],[18,19],[19,20],[0,17]]
};
const VISION_READY_HOLD_MS=120;
const VISION_RELEASE_LOST_MS=140;
const VISION_PANO_CALL_MS=240;
const VISION_PANO_POCKET_MS=220;
const VISION_PANO_MAX_POSE_GAP_MS=280;
const VISION_PANO_LOST_MS=300;
/* “看不到你”语音提示:必须连续丢失这么久才播,避免出手瞬间手腕出画就被念一次 */
const VISION_LOST_PROMPT_MS=2000;
const VISION_LOST_COOLDOWN_MS=9000;
const _visionDockPoint=typeof THREE!=="undefined"?new THREE.Vector3():null;
function visionSyncFrameGeometry(video){
  if(!video)return VISION.frame;
  const w=video.videoWidth||0,h=video.videoHeight||0;if(!w||!h)return VISION.frame;
  const frame=VISION.frame,pixels=w*h,scale=Math.min(1,Math.sqrt(VISION_INFERENCE_MAX_PIXELS/pixels));
  const sourceAspect=w/h,sourcePortrait=h>w,displayPortrait=frame.requestedPortrait||sourcePortrait;
  frame.width=w;frame.height=h;frame.aspect=sourceAspect;frame.sourcePortrait=sourcePortrait;frame.portrait=displayPortrait;
  frame.displayAspect=displayPortrait?9/16:sourceAspect;frame.cropPortrait=false;
  frame.inferWidth=Math.max(2,Math.round(w*scale/2)*2);frame.inferHeight=Math.max(2,Math.round(h*scale/2)*2);
  const stage=video.closest&&video.closest(".visionStage"),preview=$("visionPreview");
  if(stage)stage.style.setProperty("--vision-aspect",displayPortrait?"9 / 16":w+" / "+h);
  if(preview){preview.dataset.orientation=displayPortrait?"portrait":"landscape";preview.dataset.crop="none";preview.dataset.sourceOrientation=sourcePortrait?"portrait":"landscape";}
  document.documentElement.dataset.visionFrame=w+"x"+h;
  return frame;
}
function visionInferenceSource(video){
  const frame=visionSyncFrameGeometry(video),pixels=frame.width*frame.height;
  if(!pixels||pixels<=VISION_INFERENCE_MAX_PIXELS)return video;
  const w=frame.inferWidth,h=frame.inferHeight;
  if(!frame.inferCanvas){frame.inferCanvas=document.createElement("canvas");frame.inferCtx=frame.inferCanvas.getContext("2d",{alpha:false});}
  if(frame.inferCanvas.width!==w||frame.inferCanvas.height!==h){frame.inferCanvas.width=w;frame.inferCanvas.height=h;}
  frame.inferCtx.drawImage(video,0,0,w,h);frame.inferWidth=w;frame.inferHeight=h;
  return frame.inferCanvas;
}
function visionOrientationInvalid(){return visionPointerCoarse()&&innerWidth>innerHeight;}
window.AIBAVisionFrame=Object.freeze({descriptor:()=>({width:VISION.frame.width,height:VISION.frame.height,aspect:VISION.frame.aspect,sourcePortrait:VISION.frame.sourcePortrait,displayAspect:VISION.frame.displayAspect,portrait:VISION.frame.portrait,cropPortrait:VISION.frame.cropPortrait,requestedPortrait:VISION.frame.requestedPortrait,mirrored:true,inferWidth:VISION.frame.inferWidth,inferHeight:VISION.frame.inferHeight})});
function visionLostPromptActive(){
  if(typeof PAUSE!=="undefined"&&PAUSE.on)return false;
  if(G.cutAway||G.battleCut)return false;
  if(G.state==="round")return !G.practice&&G.running&&!G.buzzed;
  if(G.state==="tiebreak")return !G.buzzed&&(G.canShoot||G.charging||G.shotIdx>0);
  if(G.state==="battle")return G.running&&!G.battleOver;
  if(G.state==="rackrush")return G.running&&!G.buzzed;
  if(G.state==="lastshot")return G.running&&!G.buzzed;
  if(G.state==="panoramic")return G.running&&!G.buzzed;
  return false;
}
function visionGameActive(){
  if(G.state==="panoramic"){
    return G.canShoot&&G.running&&!PAUSE.on&&!G.passCatch?.active&&
      (VISION.ownsCharge||window.AIBAPanoramic?.visionStationary());
  }
  return (G.state==="round"||G.state==="tiebreak"||G.state==="battle"||G.state==="rackrush"||G.state==="lastshot")&&G.canShoot&&!G.cutAway&&!G.battleCut;
}
function resetVisionGesture(sm){
  sm.phase="idle";sm.holdStart=0;sm.pocketPoseAt=0;sm.chargeStart=0;sm.lastSeen=0;sm.cooldownUntil=0;sm.releaseFlashUntil=0;
  sm.chargeBaseY=0;sm.releaseLineY=VISION.releaseLineY;sm.power=0;sm.lastPowerAt=0;
}
function visionResetTracking(resetBody){
  VISION.tracking={left:null,right:null,prevLeft:null,prevRight:null,lastValidAt:0,lastAnyAt:0};
  VISION.panoramicCall.start=VISION.panoramicCall.lastPose=0;
  if(resetBody){
    VISION.body={samples:[],startedAt:0,ready:false,noseY:.23,shoulderY:.39,hipY:.66,centerX:.5,shoulderW:.22,bodyH:.27,releaseLineY:.32,hipVisible:false,lastAt:0};
    VISION.releaseLineY=.32;
  }
}
function visionUpdateChargePower(sm,sample,now){
  if(!sm.chargeStart)return sm.power||0;
  sm.power=clamp((typeof G!=="undefined"&&G.charging)?G.power:(sm.power||0),0,100);
  sm.lastPowerAt=now;
  return sm.power||0;
}
function visionOffballState(){
  if(typeof G==="undefined"||!G||G.state!=="lastshot")return null;
  const st=window.AIBALastShotSequence?.state?.();
  return st&&st.on&&st.offball?st:null;
}
function visionGestureStep(sm,sample,now){
  const event={type:"none",phase:sm.phase,progress:0,power:sm.power||0};
  const offSt=visionOffballState();
  const panoramic=G.state==="panoramic";
  const freshPose=VISION.lastPoseAt===now;
  const readyHoldMs=panoramic?VISION_PANO_POCKET_MS:(offSt&&G.canShoot)?30:VISION_READY_HOLD_MS;
  if(sample.hasHands)sm.lastSeen=now;
  if(sm.phase==="cooldown"){
    if(now<sm.releaseFlashUntil){event.phase="release";event.progress=1;return event;}
    if(now>=sm.cooldownUntil&&!sample.readyHold){sm.phase="idle";}
    event.phase=sm.phase;return event;
  }
  if(!sample.valid){
    const lostMs=sample.lostMs==null?9999:sample.lostMs;
    if(sm.phase==="charging"){
      if(panoramic){
        if(lostMs>=VISION_PANO_LOST_MS){
          resetVisionGesture(sm);event.type="cancel";event.phase="idle";return event;
        }
        event.progress=clamp((sm.power||0)/100,0,1);return event;
      }
      if(lostMs>VISION_RELEASE_LOST_MS){
        sm.phase="cooldown";sm.cooldownUntil=now+400;sm.releaseFlashUntil=now+220;
        event.type="release";event.auto=true;event.phase="release";event.progress=1;event.power=sm.power||0;return event;
      }
      event.phase=sm.phase;event.progress=clamp((sm.power||0)/100,0,1);event.power=sm.power||0;return event;
    }
    if(sm.phase==="armed"&&(panoramic||lostMs>250)){sm.phase="idle";sm.holdStart=0;}
    event.phase=sm.phase;return event;
  }
  if(sm.phase==="idle"){
    if(sample.readyEnter&&(!panoramic||freshPose)){
      sm.phase="armed";sm.holdStart=now;
      if(panoramic)sm.pocketPoseAt=now;
      if(readyHoldMs<=35){
        // Catch-and-shoot instant charge in 5v5 off-ball mode!
        sm.phase="charging";sm.chargeStart=now;sm.lastPowerAt=now;sm.power=0;
        sm.chargeBaseY=sample.readyY||sample.liftY||VISION.body.hipY;sm.releaseLineY=sample.releaseLineY||VISION.releaseLineY;
        event.type="charge";event.progress=0;event.power=0;
      }
    }
    event.phase=sm.phase;return event;
  }
  if(sm.phase==="armed"){
    if(!sample.readyHold){sm.phase="idle";sm.holdStart=0;event.phase=sm.phase;return event;}
    if(panoramic&&freshPose){
      if(now-sm.pocketPoseAt>VISION_PANO_MAX_POSE_GAP_MS)sm.holdStart=now;
      sm.pocketPoseAt=now;
    }
    event.progress=clamp((now-sm.holdStart)/readyHoldMs,0,1);
    if(now-sm.holdStart>=readyHoldMs&&(!panoramic||freshPose)){
      sm.phase="charging";sm.chargeStart=now;sm.lastPowerAt=now;sm.power=0;
      sm.chargeBaseY=sample.readyY||sample.liftY||VISION.body.hipY;sm.releaseLineY=sample.releaseLineY||VISION.releaseLineY;
      event.type="charge";event.progress=0;event.power=0;
    }
    event.phase=sm.phase;return event;
  }
  if(sm.phase==="charging"){
    const power=visionUpdateChargePower(sm,sample,now);
    event.power=power;event.progress=clamp(power/100,0,1);
    if(sample.release){
      sm.phase="cooldown";sm.cooldownUntil=now+400;sm.releaseFlashUntil=now+220;
      event.type="release";event.phase="release";event.progress=1;event.power=power;return event;
    }
    if(now-sm.chargeStart>2600){
      if(panoramic){
        resetVisionGesture(sm);event.type="cancel";event.phase="idle";event.progress=0;return event;
      }
      sm.phase="cooldown";sm.cooldownUntil=now+400;sm.releaseFlashUntil=now+220;
      event.type="release";event.auto=true;event.phase="release";event.progress=1;event.power=power;return event;
    }
  }
  return event;
}
function visionConfidence(p){return p?(p.visibility==null?(p.presence==null?1:p.presence):p.visibility):0;}
function visionMedian(vals){
  vals=vals.filter(Number.isFinite).sort((a,b)=>a-b);
  if(!vals.length)return 0;
  const m=vals.length>>1;
  return vals.length%2?vals[m]:(vals[m-1]+vals[m])*.5;
}
function visionGoodPoint(lm,i,min){
  const p=lm&&lm[i];return p&&visionConfidence(p)>=(min==null ? .35 : min)?p:null;
}
function visionBodyCandidate(lm){
  const nose=visionGoodPoint(lm,0,.3),sL=visionGoodPoint(lm,11,.32),sR=visionGoodPoint(lm,12,.32),hL=visionGoodPoint(lm,23,.28),hR=visionGoodPoint(lm,24,.28);
  if(!sL||!sR)return null;
  const hipVisible=!!(hL&&hR);
  const shoulderY=(sL.y+sR.y)*.5,hipY=hipVisible?(hL.y+hR.y)*.5:null,centerX=hipVisible?(sL.x+sR.x+hL.x+hR.x)*.25:(sL.x+sR.x)*.5;
  const headSpan=nose?Math.max(.08,shoulderY-nose.y):.14;
  const estHipY=clamp(shoulderY+headSpan*1.75,.58,.88);
  const yHip=hipVisible?hipY:estHipY;
  const shoulderW=Math.abs(sL.x-sR.x),hipW=hipVisible?Math.abs(hL.x-hR.x):shoulderW*.92,bodyH=clamp(yHip-shoulderY,.16,.5);
  const noseY=nose?nose.y:clamp(shoulderY-bodyH*.58,0,1);
  const releaseLineY=clamp(noseY+(shoulderY-noseY)*.6,.08,shoulderY-bodyH*.08);
  return {noseY,shoulderY,hipY:yHip,centerX,shoulderW:Math.max(shoulderW,hipW*.85,.12),bodyH,releaseLineY,hipVisible};
}
function visionUpdateBodyCalib(lm,now){
  const b=VISION.body,raw=visionBodyCandidate(lm);
  if(!b.startedAt)b.startedAt=now;
  if(raw){
    b.samples.push({t:now,...raw});
    b.samples=b.samples.filter(s=>now-s.t<=2200).slice(-48);
    const med={};
    for(const k of ["noseY","shoulderY","hipY","centerX","shoulderW","bodyH","releaseLineY"])med[k]=visionMedian(b.samples.map(s=>s[k]));
    const a=b.ready?.16:1;
    for(const k of Object.keys(med))b[k]=b[k]*(1-a)+med[k]*a;
    b.hipVisible=b.samples.slice(-8).some(s=>s.hipVisible);
    b.ready=b.samples.length>=2;
    b.lastAt=now;
  }
  return b;
}
function visionReadyAreaBounds(area,boost){
  if(area&&area.left!=null){
    return {
      left:clamp(area.left-(boost||0),0,1),
      right:clamp(area.right+(boost||0),0,1),
      top:clamp(area.top-(boost||0)*.75,0,1),
      bottom:clamp(area.bottom,0,1)
    };
  }
  const grow=boost||0,bottom=area.bottom==null?area.y+area.h*.5:area.bottom;
  return {
    left:area.x-area.w*.5-grow,
    right:area.x+area.w*.5+grow,
    top:bottom-area.h-grow*.75,
    bottom:Math.min(1,bottom)
  };
}
function visionPointInReadyArea(p,area,boost){
  if(!p)return false;
  const b=visionReadyAreaBounds(area,boost);
  return p.x>=b.left&&p.x<=b.right&&p.y>=b.top&&p.y<=b.bottom;
}
function visionPalm(hand){
  const ids=[0,5,9,13,17],valid=ids.map(i=>hand&&hand[i]).filter(Boolean);if(!valid.length)return null;
  return valid.reduce((p,v)=>({x:p.x+v.x/valid.length,y:p.y+v.y/valid.length}),{x:0,y:0});
}
function visionHandLead(hand){
  const tips=[8,12,16,20,4].map(i=>hand&&hand[i]).filter(Boolean);
  return tips.length?tips.reduce((top,p)=>p.y<top.y?p:top):visionPalm(hand);
}
function visionDynamicReadyArea(body){
  const xHalf=clamp(body.shoulderW*2.15,.32,.49);
  const top=body.hipVisible?body.hipY-body.bodyH*.03:Math.max(.6,body.shoulderY+body.bodyH*.45);
  return {left:body.centerX-xHalf,right:body.centerX+xHalf,top:clamp(top,.54,.88),bottom:1};
}
function visionInBodyReady(p,body,armed){
  if(!p)return false;
  // In 5v5 off-ball mode the player sidesteps across the full camera frame — never lock ready box to old centerX,
  // and accept chest/waist shooting pocket immediately on catch so you can charge right away!
  if(visionOffballState()){
    const pocketTop=clamp((body.shoulderY||.40)+(body.bodyH||.26)*(armed?.10:.18),.44,.76);
    return p.x>=.02&&p.x<=.98&&p.y>=pocketTop&&p.y<=1;
  }
  const boost=armed?.055:.025;
  if(visionPointInReadyArea(p,VISION.readyArea,boost))return true;
  const top=body.hipVisible?(armed?body.hipY-body.bodyH*.08:body.hipY-body.bodyH*.03):(armed?Math.max(.54,body.shoulderY+body.bodyH*.36):Math.max(.6,body.shoulderY+body.bodyH*.45));
  const area=visionDynamicReadyArea(body),b=visionReadyAreaBounds(area,0);
  return p.x>=b.left&&p.x<=b.right&&p.y>=top&&p.y<=b.bottom;
}
function visionTrackWrists(lm,now,poseAt=now){
  const tr=VISION.tracking;
  if(poseAt!==tr.poseAt){
    visionRecordWrists(lm,poseAt);
    tr.poseAt=poseAt;
  }
  const freshMs=G.state==="panoramic"?215:visionOffballState()?190:130;
  const fresh=side=>{
    const p=tr[side];if(!p||now-p.t>=330)return null;
    return {...p,current:now-p.t<freshMs,age:now-p.t};
  };
  return {left:fresh("left"),right:fresh("right")};
}
function visionRecordWrists(lm,now){
  const tr=VISION.tracking,alpha=.45,raw={left:visionGoodPoint(lm,15,.32),right:visionGoodPoint(lm,16,.32)};
  let count=0;
  for(const side of ["left","right"]){
    const p=raw[side];
    if(!p)continue;
    count++;
    const prev=tr[side];
    tr["prev"+(side==="left"?"Left":"Right")]=prev?{...prev}:null;
    tr[side]=prev?{x:prev.x*(1-alpha)+p.x*alpha,y:prev.y*(1-alpha)+p.y*alpha,t:now,raw:p}:{x:p.x,y:p.y,t:now,raw:p};
  }
  if(count){tr.lastValidAt=now;tr.lastAnyAt=now;}
}
function visionWristCrossedRelease(side,line,now){
  const tr=VISION.tracking,p=tr[side],prev=tr["prev"+(side==="left"?"Left":"Right")];
  if(!p)return false;
  const raw=p.raw||p,prevRaw=prev&&(prev.raw||prev);
  if(raw&&raw.y<=line)return true;
  if(prevRaw&&prevRaw.y>line&&raw&&raw.y<=line)return true;
  if(p.y<=line)return true;
  if(!prev)return false;
  const dt=Math.max(16,p.t-prev.t),vy=(p.y-prev.y)/dt;
  const crossed=prev.y>line&&p.y<=line;
  const projected=p.y+vy*Math.min(90,dt*1.5);
  return crossed||(prev.y>line&&p.y<prev.y-.012&&projected<=line);
}
function visionPanoramicPose(lm){
  const body=visionBodyCandidate(lm);
  if(!body)return null;
  const {centerX,shoulderW,shoulderY,bodyH,noseY}=body;
  const readyArea={
    left:centerX-shoulderW*.58,right:centerX+shoulderW*.58,
    top:shoulderY+bodyH*.48,bottom:shoulderY+bodyH*1.38
  };
  const left=visionGoodPoint(lm,15,.50),right=visionGoodPoint(lm,16,.50);
  const callLine=noseY+bodyH*.045;
  return {
    readyArea,callLine,left,right,releaseLine:body.releaseLineY,
    raised:!!((left&&left.y<=callLine)||(right&&right.y<=callLine)),
    pocket:!!(left&&right&&visionPointInReadyArea(left,readyArea,0)&&visionPointInReadyArea(right,readyArea,0)&&
      Math.abs(left.x-right.x)<=shoulderW*.85&&Math.abs(left.y-right.y)<=bodyH*.30)
  };
}
function visionLandmarkSample(lm,handLandmarks,now){
  const poseFresh=now-(VISION.lastPoseAt||0)<450;
  const panoramic=G.state==="panoramic";
  const body=visionUpdateBodyCalib(poseFresh?lm:null,now),tracked=poseFresh?visionTrackWrists(lm,now,panoramic?VISION.lastPoseAt:now):{left:null,right:null};
  const currentLeft=tracked.left&&tracked.left.current?tracked.left:null,currentRight=tracked.right&&tracked.right.current?tracked.right:null;
  const wrists=[tracked.left,tracked.right].filter(Boolean),currentWrists=[currentLeft,currentRight].filter(Boolean),hasHands=currentWrists.length>0;
  const lostMs=panoramic||!hasHands?now-(VISION.tracking.lastValidAt||0):0;
  const panoPose=panoramic&&poseFresh?visionPanoramicPose(lm):null;
  const armed=VISION.machine.phase==="armed"||VISION.machine.phase==="charging";
  const readyEnter=panoramic?!!panoPose?.pocket:!!(currentLeft&&currentRight&&visionInBodyReady(currentLeft,body,false)&&visionInBodyReady(currentRight,body,false));
  const readyHold=panoramic?readyEnter:!!(currentLeft&&currentRight&&visionInBodyReady(currentLeft,body,true)&&visionInBodyReady(currentRight,body,true));
  const releaseLine=panoramic?(VISION.machine.phase==="charging"?VISION.machine.releaseLineY:
    (panoPose?.releaseLine??body.releaseLineY)):VISION.releaseLineY;
  const release=panoramic?!!(panoPose&&VISION.lastPoseAt===now&&
    ((panoPose.left&&panoPose.left.y<=releaseLine)||(panoPose.right&&panoPose.right.y<=releaseLine))):
    !!((currentLeft&&visionWristCrossedRelease("left",releaseLine,now))||
       (currentRight&&visionWristCrossedRelease("right",releaseLine,now)));
  const liftSource=currentWrists.length?currentWrists:wrists;
  const liftY=liftSource.length?liftSource.reduce((m,p)=>Math.min(m,p.y),1):null;
  const readyY=currentLeft&&currentRight?(currentLeft.y+currentRight.y)*.5:liftY;
  const upperReady=poseFresh&&!!lm&&visionGoodPoint(lm,11,.32)&&visionGoodPoint(lm,12,.32);
  const valid=(body.ready||upperReady)&&(hasHands||((VISION.machine.phase==="charging"||VISION.machine.phase==="armed")&&lostMs<VISION_RELEASE_LOST_MS));
  const sample={valid,hasHands,ready:readyEnter,readyEnter,readyHold,release,handCount:wrists.length,palms:[],readyPoints:wrists,releasePoints:wrists,
    liftY,readyY,lostMs,body,readyArea:panoPose?.readyArea||visionDynamicReadyArea(body),releaseLineY:releaseLine,now,panoPose};
  VISION.lastSample=sample;return sample;
}
function visionClampPx(v,min,max){return Math.max(min,Math.min(max,v));}
function visionClearPreviewDock(wrap){
  if(!wrap)return;
  delete wrap.dataset.dock;
  wrap.style.removeProperty("--vision-x");wrap.style.removeProperty("--vision-y");
  VISION.dock.name="";VISION.dock.stance="";VISION.dock.lockedUntil=0;
  delete document.documentElement.dataset.visionDock;
}
function visionLivePlayState(){return G.state==="round"||G.state==="tiebreak"||G.state==="battle"||G.state==="rackrush"||G.state==="lastshot";}
function visionPreviewPlayState(){return visionLivePlayState()||G.state==="pregame"||G.state==="rushintro"||G.state==="rushbetween";}
/* ---------------- 摄像头预览折叠 ----------------
   熟练玩家不想一直被自己的摄像头画面干扰,但仍要用体感。
   折叠后小条上只保留两件事:还在不在跟踪、当前什么阶段 —— 这两个信息
   本来就由 data-phase(配色)和 #visionTrackFill(进度)承载,直接复用。 */
const VISION_FOLD_KEY="aiba_vision_fold";
/* 折叠态下 video 必须留在布局里。推理循环靠 video.currentTime 往前走判断新帧,
   一旦 display:none,部分浏览器(iOS Safari 尤其)会停止推进解码 ——
   画面收起来了、体感也悄悄失灵,而且不报错。这是这套设计最危险的失败模式,
   所以 CSS 里折叠是把 .visionStage 压成 1×1 + overflow:hidden,绝不 display:none。
   下面这个看门狗是安全网:折叠时如果帧长时间不推进,强制展开并提示。 */
const VISION_STALL_MS=1500;
function visionFoldLoad(){
  try{return localStorage.getItem(VISION_FOLD_KEY)==="1";}catch(e){return false;}
}
function visionFoldSave(on){
  try{localStorage.setItem(VISION_FOLD_KEY,on?"1":"0");}catch(e){}
}
/* 有几种情况必须强制展开,否则玩家会卡住且不知道为什么。
   返回非空字符串表示"被谁强制展开的",用于展开后不立刻收回。 */
function visionForceExpandReason(){
  if(VISION.orientationBlocked)return "orientation";
  if(!VISION.enabled||VISION.loading)return "starting";
  const wrap=$("visionPreview");
  if(wrap&&wrap.dataset.tutorial)return "tutorial";           // 新手引导接管时优先
  if(wrap&&wrap.dataset.phase==="error")return "error";
  if(VISION.body&&!VISION.body.ready)return "calibrating";    // 身体标定中
  if(typeof visionLostPromptActive==="function"&&visionLostPromptActive()
     &&VISION.tracking&&performance.now()-(VISION.tracking.lastValidAt||0)>1200)return "lost";
  return "";
}
function visionFoldActive(){
  if(!VISION.fold.on)return false;
  return !visionForceExpandReason();
}
function visionApplyFold(wrap){
  wrap=wrap||$("visionPreview");
  if(!wrap)return;
  const reason=VISION.fold.on?visionForceExpandReason():"";
  VISION.fold.forcedBy=reason;
  const folded=VISION.fold.on&&!reason;
  if(folded)wrap.dataset.fold="1";else delete wrap.dataset.fold;
  if(reason)wrap.dataset.foldForced=reason;else delete wrap.dataset.foldForced;
  const btn=$("visionFoldBtn");
  if(btn){
    btn.textContent=folded?"⌃":"⌄";
    btn.setAttribute("aria-label",folded?"展开摄像头预览":"收起摄像头预览");
    btn.setAttribute("aria-expanded",folded?"false":"true");
  }
}
function setVisionFold(on,event){
  if(event){event.stopPropagation();event.preventDefault();}
  VISION.fold.on=!!on;
  visionFoldSave(VISION.fold.on);
  VISION.fold.stallSince=0;
  visionApplyFold();
  visionClearPreviewDock($("visionPreview"));   // 尺寸变了,停靠要重算
  return VISION.fold.on;
}
function toggleVisionFold(event){return setVisionFold(!VISION.fold.on,event);}
/* 折叠时盯着帧有没有继续推进。停太久说明浏览器把隐藏的 video 停了,
   立刻展开 + 提示,免得玩家以为体感坏了。 */
function visionFoldWatchdog(now,videoTime){
  if(!VISION.fold.on||!VISION.enabled)return;
  if(videoTime!==VISION.fold.lastFrameAt){
    VISION.fold.lastFrameAt=videoTime;VISION.fold.stallSince=0;return;
  }
  if(!VISION.fold.stallSince){VISION.fold.stallSince=now;return;}
  if(now-VISION.fold.stallSince<VISION_STALL_MS)return;
  VISION.fold.stallSince=0;
  setVisionFold(false);
  if(typeof toast==="function")toast("摄像头画面已展开 · 收起状态下取不到画面","#ffd23f");
}
function visionSyncPreviewVisibility(wrap){
  if(!wrap)return;
  wrap.style.display=(VISION.desired&&(visionPreviewPlayState()||VISION.orientationBlocked))?"block":"none";
  visionApplyFold(wrap);
}
function visionDockStanceKey(){
  const x=P&&P.pos?Math.round(P.pos.x*10):0,z=P&&P.pos?Math.round(P.pos.z*10):0;
  const mode=typeof CAM!=="undefined"&&CAM?CAM.mode:"";
  const spot=G.mode==="battle"?(G.battleSpot||0):"";
  return [G.mode,G.state,spot,mode,x,z,innerWidth,innerHeight].join(":");
}
function visionPlayerScreenRect(){
  if(!_visionDockPoint||typeof P==="undefined"||!P||!P.pos||typeof camera==="undefined"||!camera)return null;
  const W=innerWidth,H=innerHeight,jump=P.jump||0;
  const pts=[
    [P.pos.x,P.pos.y||0,P.pos.z],
    [P.pos.x,1.05+jump,P.pos.z],
    [P.pos.x,1.96+jump,P.pos.z],
    [P.pos.x-.5,.86+jump,P.pos.z],
    [P.pos.x+.5,.86+jump,P.pos.z]
  ];
  let minX=Infinity,minY=Infinity,maxX=-Infinity,maxY=-Infinity,seen=0;
  for(const p of pts){
    _visionDockPoint.set(p[0],p[1],p[2]).project(camera);
    if(!Number.isFinite(_visionDockPoint.x)||!Number.isFinite(_visionDockPoint.y)||_visionDockPoint.z>1)continue;
    const x=(_visionDockPoint.x*.5+.5)*W,y=(-_visionDockPoint.y*.5+.5)*H;
    minX=Math.min(minX,x);maxX=Math.max(maxX,x);minY=Math.min(minY,y);maxY=Math.max(maxY,y);seen++;
  }
  if(!seen)return null;
  const mobile=innerWidth<=600,padX=mobile?46:62,padTop=mobile?42:56,padBottom=mobile?58:72;
  minX=visionClampPx(minX-padX,0,W);maxX=visionClampPx(maxX+padX,0,W);
  minY=visionClampPx(minY-padTop,0,H);maxY=visionClampPx(maxY+padBottom,0,H);
  return {left:minX,top:minY,right:maxX,bottom:maxY,cx:(minX+maxX)*.5,cy:(minY+maxY)*.5};
}
function visionOverlapArea(a,b){
  const w=Math.max(0,Math.min(a.right,b.right)-Math.max(a.left,b.left));
  const h=Math.max(0,Math.min(a.bottom,b.bottom)-Math.max(a.top,b.top));
  return w*h;
}
function visionPreviewCandidates(wrap){
  const W=innerWidth,H=innerHeight,box=wrap.getBoundingClientRect();
  const w=box.width||142,h=box.height||300,m=10,mobile=innerWidth<=600;
  const left=m,right=Math.max(m,W-w-m),midTop=visionClampPx((H-h)*.5,m,Math.max(m,H-h-m));
  const lowBottom=mobile?8:18,lowTop=visionClampPx(H-h-lowBottom,m,Math.max(m,H-h-m));
  const make=(name,x,y,side,zone)=>({name,side,zone,rect:{left:x,top:y,right:x+w,bottom:y+h,cx:x+w*.5,cy:y+h*.5}});
  return mobile?[
    make("left-low",left,lowTop,"left","low"),
    make("right-low",right,lowTop,"right","low")
  ]:[
    make("left-mid",left,midTop,"left","mid"),
    make("right-mid",right,midTop,"right","mid"),
    make("left-low",left,lowTop,"left","low"),
    make("right-low",right,lowTop,"right","low")
  ];
}
function visionDockScore(candidate,player,current,preferred){
  let score=visionOverlapArea(candidate.rect,player)*3;
  const W=innerWidth,H=innerHeight;
  if(candidate.name===current)score-=6200;
  if(candidate.name===preferred)score-=2400;
  if(player.cx<W*.42&&candidate.side==="left")score+=32000*(1-player.cx/(W*.42));
  if(player.cx>W*.58&&candidate.side==="right")score+=32000*((player.cx-W*.58)/(W*.42));
  if(player.cy>H*.58&&candidate.zone==="low")score+=9000*((player.cy-H*.58)/(H*.42));
  return score;
}
function visionUpdatePreviewDock(now){
  const wrap=$("visionPreview");if(!wrap)return;
  visionSyncPreviewVisibility(wrap);
  const setup=G.state==="menu"||G.state==="diff";
  if(setup||!visionPreviewPlayState()){visionClearPreviewDock(wrap);return;}
  /* 折叠成小条之后本来就不会挡住球员,不用每帧再挑停靠位;固定贴边即可。 */
  if(visionFoldActive()){visionClearPreviewDock(wrap);return;}
  const stance=visionDockStanceKey(),current=wrap.dataset.dock||"";
  if(current&&VISION.dock.stance===stance)return;
  const playerRect=visionPlayerScreenRect();
  if(!playerRect){
    if(!current)visionClearPreviewDock(wrap);
    return;
  }
  const candidates=visionPreviewCandidates(wrap),preferred=innerWidth<=600?"left-low":"left-mid";
  let best=candidates[0],bestScore=Infinity;
  for(const candidate of candidates){
    const score=visionDockScore(candidate,playerRect,current,preferred);
    if(score<bestScore){best=candidate;bestScore=score;}
  }
  if(current&&best.name!==current&&now<VISION.dock.lockedUntil)return;
  wrap.dataset.dock=best.name;
  wrap.style.setProperty("--vision-x",Math.round(best.rect.left)+"px");
  wrap.style.setProperty("--vision-y",Math.round(best.rect.top)+"px");
  VISION.dock.name=best.name;VISION.dock.stance=stance;
  if(best.name!==current)VISION.dock.lockedUntil=now+360;
  document.documentElement.dataset.visionDock=best.name;
}
function visionSetUI(phase,label,progress){
  const wrap=$("visionPreview"),state=$("visionState"),fill=$("visionTrackFill");if(!wrap)return;
  wrap.dataset.phase=phase;wrap.dataset.context=(G.state==="menu"||G.state==="diff")?"setup":"game";
  visionUpdatePreviewDock(performance.now());
  if(state)state.textContent=label;if(fill)fill.style.height=(clamp(progress||0,0,1)*100)+"%";
}
function visionPhaseLabel(step,sample){
  if(window.AIBAPanoramic?.waitingForCall()){
    return window.AIBAPanoramic.visionStationary()?"单手举到脸侧，稍停一下要球":"自由走位 · 停稳后举手要球";
  }
  if(G.state==="panoramic"&&(G.passCatch?.active||!G.canShoot))return G.passCatch?.active?"接球中":"投篮后可继续走位";
  if(sample&&sample.body&&!sample.body.ready)return"身体标定中";
  if(step.phase==="armed")return"双手锁定 "+Math.round(step.progress*100)+"%";
  if(step.phase==="charging"){
    const blind=VISION.liveControl&&typeof curShot==="function"&&barHiddenFor(curShot());
    const p=Math.round((VISION.liveControl&&G.charging?G.power:(step.power||step.progress*100)));
    return blind?"任一手越过上方出手线":"蓄力 · "+p+"%";
  }
  if(step.phase==="release")return"越线触发 · 出手";
  if(step.phase==="cooldown")return"动作复位";
  if(sample&&!sample.hasHands&&sample.lostMs>2000)return"回到画面中";
  if(G.state==="panoramic")return "停稳 · 双手合到腰前蓄力";
  return"双手放入下方蓄力框";
}
function visionRoundedRect(g,x,y,w,h,r){
  g.beginPath();g.moveTo(x+r,y);g.lineTo(x+w-r,y);g.quadraticCurveTo(x+w,y,x+w,y+r);
  g.lineTo(x+w,y+h-r);g.quadraticCurveTo(x+w,y+h,x+w-r,y+h);g.lineTo(x+r,y+h);
  g.quadraticCurveTo(x,y+h,x,y+h-r);g.lineTo(x,y+r);g.quadraticCurveTo(x,y,x+r,y);
}
function drawVisionReadyArea(g,area,w,h,color,active){
  const b=visionReadyAreaBounds(area,0),line=Math.max(2,w/280);
  const x=b.left*w+line*.5,y=b.top*h+line*.5,rw=(b.right-b.left)*w-line,rh=(b.bottom-b.top)*h-line,r=Math.min(rh*.18,14);
  g.save();g.globalAlpha=active?.12:.04;g.fillStyle=color;visionRoundedRect(g,x,y,rw,rh,r);g.fill();
  g.globalAlpha=active?.92:.45;g.strokeStyle=color;g.lineWidth=line;g.setLineDash(active?[]:[10,8]);visionRoundedRect(g,x,y,rw,rh,r);g.stroke();
  g.restore();
}
function drawVisionReleaseLine(g,lineY,w,h,active){
  const y=lineY*h;
  g.save();g.fillStyle="#ffffff";g.globalAlpha=active?.14:.06;g.fillRect(0,0,w,y);
  g.strokeStyle="#ffffff";g.globalAlpha=active?.96:.62;g.lineWidth=Math.max(2,w/260);g.setLineDash(active?[]:[10,8]);
  g.beginPath();g.moveTo(0,y);g.lineTo(w,y);g.stroke();g.restore();
}
function drawVisionOffballCallZone(g,w,h,play){
  const lineY=clamp((play&&play.callLineY)||.34,.14,.48);
  const y=lineY*h;
  const open=!!(play&&play.openNow&&play.countdown<=0);
  const raised=!!(play&&play.raisedAt!==null);
  const pulse=.5+.5*Math.sin(performance.now()*.009);
  g.save();
  // Translucent overhead reach zone ("透明伸手触达的画面区域")
  g.fillStyle=raised?"#ffd23f":(open?"#4dff9e":"#70e8ff");
  g.globalAlpha=raised?.32:(open?(.16+.10*pulse):.06);
  g.fillRect(0,0,w,y);
  g.strokeStyle=raised?"#ffe77a":(open?"#6dffb0":"#70e8ff");
  g.globalAlpha=raised?.98:(open?.92:.38);
  g.lineWidth=Math.max(2,w/210);
  g.setLineDash(raised?[]:[8,6]);
  g.beginPath();g.moveTo(0,y);g.lineTo(w,y);g.stroke();
  if(open||raised){
    g.setLineDash([]);
    g.fillStyle=raised?"#fff5b8":"#d8ffea";
    g.globalAlpha=.96;
    g.font=`bold ${Math.max(12,Math.round(w*.052))}px system-ui,sans-serif`;
    g.textAlign="center";
    g.fillText(raised?"传球来了!":"▲ 双手伸入此区要球 ▲",w*.5,Math.max(18,y*.56));
  }
  g.restore();
}
function drawVisionPose(lm,handLandmarks,sample,phase){
  const cv=$("visionCanvas"),video=$("visionVideo");if(!cv||!video)return;
  /* 折叠时预览里看不到这张 canvas,但录像的 PIP 还要用它画骨架(方案 C),
     所以只有"折叠且没在录制"时才真的跳过绘制。 */
  if(visionFoldActive()&&!(window.AIBARecorder&&window.AIBARecorder.capturing&&window.AIBARecorder.capturing()))return;
  const frame=visionSyncFrameGeometry(video),w=frame.inferWidth||288,h=frame.inferHeight||512;if(cv.width!==w||cv.height!==h){cv.width=w;cv.height=h;}
  const g=cv.getContext("2d");g.clearRect(0,0,w,h);
  const offSt=visionOffballState();
  if(offSt&&window.AIBALastShotSequence?.waitingForCall?.()){
    drawVisionOffballCallZone(g,w,h,offSt.offball);
  }else if(window.AIBAPanoramic?.waitingForCall()){
    if(sample?.panoPose)drawVisionReleaseLine(g,sample.panoPose.callLine,w,h,!!VISION.panoramicCall.start);
  }else{
    drawVisionReleaseLine(g,(sample&&sample.releaseLineY)||VISION.releaseLineY,w,h,phase==="charging"||phase==="release");
    drawVisionReadyArea(g,(sample&&sample.readyArea)||VISION.readyArea,w,h,"#70e8ff",phase==="armed");
  }
  const color=phase==="charging"?"#7CFC6B":(phase==="armed"?"#ffd23f":"#70e8ff");
  g.lineWidth=Math.max(2,w/260);g.strokeStyle=color;g.fillStyle=color;g.globalAlpha=.92;
  if(lm){
    for(const c of VISION.connections){const a=lm[c[0]],b=lm[c[1]];if(!a||!b||visionConfidence(a)<.35||visionConfidence(b)<.35)continue;g.beginPath();g.moveTo(a.x*w,a.y*h);g.lineTo(b.x*w,b.y*h);g.stroke();}
    for(const i of [0,11,12,13,14,15,16,17,18,19,20,21,22]){const p=lm[i];if(!p||visionConfidence(p)<.35)continue;g.beginPath();g.arc(p.x*w,p.y*h,i===15||i===16?5:3,0,Math.PI*2);g.fill();}
  }
  for(const hand of handLandmarks||[]){
    g.strokeStyle="#ffd23f";g.fillStyle="#fff2a3";g.lineWidth=Math.max(2,w/300);g.globalAlpha=.96;
    for(const c of VISION.handConnections){const a=hand[c[0]],b=hand[c[1]];if(!a||!b)continue;g.beginPath();g.moveTo(a.x*w,a.y*h);g.lineTo(b.x*w,b.y*h);g.stroke();}
    for(let i=0;i<hand.length;i++){const p=hand[i],tip=i===4||i===8||i===12||i===16||i===20;g.beginPath();g.arc(p.x*w,p.y*h,tip?4.2:2.4,0,Math.PI*2);g.fill();}
  }
  g.globalAlpha=1;
}
async function loadVisionModel(){
  if(VISION.landmarker)return VISION.landmarker;
  if(VISION.modelPromise)return VISION.modelPromise;
  VISION.modelPromise=(async()=>{
  const mp=await import("../vendor/mediapipe/vision_bundle.mjs");
  const files=await mp.FilesetResolver.forVisionTasks("./vendor/mediapipe/wasm");
  const options={baseOptions:{modelAssetPath:"./assets/aiba-vision/pose_landmarker_lite.task",delegate:"GPU"},runningMode:"VIDEO",numPoses:1,
    minPoseDetectionConfidence:.55,minPosePresenceConfidence:.55,minTrackingConfidence:.55,outputSegmentationMasks:false};
  if(!VISION.landmarker){
    try{VISION.landmarker=await mp.PoseLandmarker.createFromOptions(files,options);}
    catch(e){options.baseOptions.delegate="CPU";VISION.landmarker=await mp.PoseLandmarker.createFromOptions(files,options);}
  }
  return VISION.landmarker;
  })();
  try{return await VISION.modelPromise;}
  finally{VISION.modelPromise=null;}
}
function prewarmVisionControl(reason){
  if(!VISION.supported||VISION.landmarker||VISION.loading||!VISION.desired)return;
  const run=()=>loadVisionModel().catch(()=>{});
  if("requestIdleCallback" in window)requestIdleCallback(run,{timeout:1200});
  else setTimeout(run,80);
}
function cancelVisionOwnedCharge(){
  if(!VISION.ownsCharge)return;VISION.ownsCharge=false;
  if(G.charging){G.charging=false;G.power=0;const fill=$("pFill");if(fill)fill.style.height="0%";}
}
function handleVisionGesture(step){
  if(!VISION.liveControl||!visionGameActive())return;
  if(step.type==="charge"){
    VISION.ownsCharge=!!startCharge();
    if(!VISION.ownsCharge)resetVisionGesture(VISION.machine);
  }else if(step.type==="release"&&VISION.ownsCharge){
    const tutorial=window.AIBAInteractiveTutorial;
    if(tutorial&&tutorial.isActive&&tutorial.isActive()&&tutorial.acceptVisionRelease&&!tutorial.acceptVisionRelease(step)){
      const sm=VISION.machine,now=performance.now();
      sm.phase="charging";sm.chargeStart=now;sm.lastPowerAt=now;sm.power=G.power;
      sm.cooldownUntil=0;sm.releaseFlashUntil=0;
      return;
    }
    VISION.ownsCharge=false;doRelease();
  }
  else if(step.type==="cancel")cancelVisionOwnedCharge();
}
function syncVisionOwnedPower(step){
  if(!VISION.ownsCharge||!G.charging||!step||step.phase!=="charging")return;
  const fill=$("pFill");if(fill)fill.style.height=Math.round(G.power)+"%";
}
// Read only fresh measurements from the existing front-camera inference.
function visionOffballSample(){
  if(!VISION.enabled||!VISION.aimMode||VISION.orientationBlocked||
     performance.now()-VISION.lastPoseAt>380)return null;
  const lm=VISION.lastPose,l=visionGoodPoint(lm,11,.50),r=visionGoodPoint(lm,12,.50);
  if(!l||!r||Math.abs(l.x-r.x)<.07)return null;
  const a=visionGoodPoint(lm,15,.45),b=visionGoodPoint(lm,16,.45);
  const width=Math.abs(l.x-r.x),line=(l.y+r.y)*.5,callLineY=line-width*.20;
  return {at:VISION.lastPoseAt,x:(l.x+r.x)*.5,width,line,callLineY,
    raised:!!(a&&b&&Math.max(a.y,b.y)<callLineY),
    lowered:!!(a&&b&&Math.min(a.y,b.y)>line+width*.12)};
}
function visionCadence(){
  const phase=VISION.machine.phase,setup=G.state==="menu"||G.state==="diff",active=visionGameActive();
  const offSt=visionOffballState();
  const rawPenalty=VISION.inferAvg>34?1.5:(VISION.inferAvg>23?1.25:1);
  const penalty=offSt?Math.min(1.18,rawPenalty):rawPenalty;
  let drawMs,poseMs,mode;
  if(offSt){
    // High-responsiveness cadence across off-ball run, pass flight, AND instant post-catch charge!
    drawMs=62;poseMs=36;mode=window.AIBALastShotSequence?.waitingForCall?.()?"offball":"gesture";
  }else if(window.AIBAPanoramic?.waitingForCall()&&window.AIBAPanoramic.visionStationary()){
    drawMs=100;poseMs=85;mode="call";
  }else if(active&&phase==="charging"){
    drawMs=82;poseMs=46;mode="gesture";
  }else if(active&&phase==="armed"){
    drawMs=88;poseMs=54;mode="gesture";
  }else if(active){
    drawMs=132;poseMs=118;mode="ready";
  }else if(setup){
    drawMs=170;poseMs=240;mode="setup";
  }else{
    drawMs=220;poseMs=420;mode="idle";
  }
  return {drawMs:drawMs*(penalty>1?1.12:1),poseMs:poseMs*penalty,mode};
}
function visionDetectTask(now,c){
  return now-(VISION.lastPoseAt||0)>=c.poseMs?"pose":null;
}
function noteVisionInference(start){
  const cost=performance.now()-start;
  VISION.inferAvg=VISION.inferAvg?VISION.inferAvg*.82+cost*.18:cost;
  document.documentElement.dataset.visionInferenceMs=VISION.inferAvg.toFixed(1);
}
function visionCanTurnAim(){
  if(typeof G==="undefined"||!G)return false;
  const offSt=visionOffballState();
  const offPass=!!(offSt&&offSt.pass&&!offSt.pass.intercepted);
  return (!!G.canShoot||offPass)&&!G.charging&&!G.moving&&!cosmicShotInFlight();
}
function visionReadFaceAim(lm){
  const nose=visionGoodPoint(lm,0,.28),eyeL=visionGoodPoint(lm,2,.25),eyeR=visionGoodPoint(lm,5,.25),
    earL=visionGoodPoint(lm,7,.25),earR=visionGoodPoint(lm,8,.25),sL=visionGoodPoint(lm,11,.28),sR=visionGoodPoint(lm,12,.28);
  if(!nose)return null;
  let headYaw=0,hasHead=false;
  if(earL&&earR){
    const hw=Math.max(.04,Math.abs(earL.x-earR.x));
    headYaw=clamp((nose.x-(earL.x+earR.x)*.5)/(hw*.5),-1.5,1.5);hasHead=true;
  }else if(eyeL&&eyeR){
    const hw=Math.max(.03,Math.abs(eyeL.x-eyeR.x));
    headYaw=clamp((nose.x-(eyeL.x+eyeR.x)*.5)/(hw*.7),-1.5,1.5);hasHead=true;
  }
  let bodyOff=0,hasBody=false;
  if(sL&&sR){
    const sw=Math.max(.08,Math.abs(sL.x-sR.x));
    bodyOff=clamp((nose.x-(sL.x+sR.x)*.5)/(sw*.45),-1.5,1.5);hasBody=true;
  }
  if(!hasHead&&!hasBody)return null;
  const rawYaw=hasHead&&hasBody?(headYaw*.6+bodyOff*.4):(hasHead?headYaw:bodyOff);
  // 右手投篮天然朝左侧（辅助手侧）略转一点，左手投篮天然朝右侧略转一点
  const lefty=typeof player!=="undefined"&&player&&!!player.lefty;
  const stanceBias=lefty?-.12:.12;
  const centered=rawYaw-stanceBias,dead=.08;
  const adj=Math.abs(centered)<dead?0:(centered-Math.sign(centered)*dead)/(1-dead);
  return clamp(adj*1.05,-1,1);
}
function visionUpdateFaceAim(lm){
  if(!VISION.aimMode||!lm){
    if(!VISION.aimMode)VISION.faceAim=0;
    return VISION.faceAim||0;
  }
  // 仅在接球待投、尚未蓄力时允许转头瞄准；蓄力与出球飞行期间锁定视角与轨迹，接新球后再解锁
  if(!visionCanTurnAim())return VISION.faceAim||0;
  const target=visionReadFaceAim(lm);
  if(target===null)return VISION.faceAim||0;
  VISION.faceAim=(VISION.faceAim||0)*.84+target*.16;
  return VISION.faceAim;
}
function advanceVisionGesture(sample,now){
  const pano=window.AIBAPanoramic;
  const call=VISION.panoramicCall;
  const active=visionGameActive();
  const canCall=VISION.liveControl&&pano?.waitingForCall()&&pano.visionStationary();
  if(!canCall||!sample.panoPose?.raised){
    call.start=call.lastPose=0;
  }else if(now===VISION.lastPoseAt){
    if(!call.start||now-call.lastPose>VISION_PANO_MAX_POSE_GAP_MS)call.start=now;
    call.lastPose=now;
    if(now-call.start>=VISION_PANO_CALL_MS&&pano.requestPass()){
      call.start=call.lastPose=0;
      VISION.faceAim=0;
    }
  }
  const canAdvance=G.state==="diff"||G.state==="menu"||active;
  if(!canAdvance){resetVisionGesture(VISION.machine);cancelVisionOwnedCharge();}
  const step=canAdvance?visionGestureStep(VISION.machine,sample,now):{
    type:"none",phase:"idle",progress:call.start?clamp((now-call.start)/VISION_PANO_CALL_MS,0,1):0
  };
  handleVisionGesture(step);
  syncVisionOwnedPower(step);
  return step;
}
function visionFrame(now){
  if(!VISION.desired)return;VISION.raf=requestAnimationFrame(visionFrame);
  if(!VISION.enabled||!VISION.landmarker)return;
  const video=$("visionVideo");if(!video)return;
  /* 看门狗要放在"没有新帧就 return"之前 —— 卡住的时候正是走不到下面的时候 */
  visionFoldWatchdog(now,video.currentTime);
  if(video.readyState<2||video.currentTime===VISION.lastVideoTime)return;
  if(visionOrientationInvalid()){
    if(!VISION.orientationBlocked){VISION.orientationBlocked=true;resetVisionGesture(VISION.machine);cancelVisionOwnedCharge();visionResetTracking(true);}
    if(now-(VISION.lastDraw||0)>240){VISION.lastDraw=now;drawVisionPose(VISION.lastPose,[],VISION.lastSample,"idle");visionSetUI("align","请保持手机竖屏",0);}
    return;
  }
  if(VISION.orientationBlocked){VISION.orientationBlocked=false;VISION.lastVideoTime=-1;visionResetTracking(true);resetVisionGesture(VISION.machine);}
  const cadence=visionCadence(),task=visionDetectTask(now,cadence),shouldDraw=now-(VISION.lastDraw||0)>=cadence.drawMs;
  if(!task&&!shouldDraw)return;
  VISION.lastVideoTime=video.currentTime;
  const started=performance.now();
  try{
    if(task==="pose"){
      const result=VISION.landmarker.detectForVideo(visionInferenceSource(video),now);VISION.lastPose=result&&result.landmarks&&result.landmarks[0]?result.landmarks[0]:null;VISION.lastPoseAt=now;
    }
    if(task)noteVisionInference(started);
  }
  catch(e){visionSetUI("error","识别暂时中断",0);return;}
  visionUpdateFaceAim(VISION.lastPose);
  const sample=visionLandmarkSample(VISION.lastPose,VISION.lastHands,now);
  const step=advanceVisionGesture(sample,now);
  /* 提示只看 sample.valid(真的追踪不到人),不能看 sample.ready —— 后者是“双手在
     蓄力框内”,每次抬手出手都会变 false,会导致每投一球就被提示一次。
     并且只在正式比赛 GO 之后到结束之前启用。模式选择、赛前倒计时、练习教学、
     暂停和比赛结束阶段都只做识别预热,不播人体丢失提示。 */
  const lostPromptActive=visionLostPromptActive();
  if(!lostPromptActive){
    VISION._lostPromptWindow=false;
    VISION._lostSince=0;
    VISION._lostPrompted=false;
  }else if(VISION.enabled&&sample){
    if(!VISION._lostPromptWindow){
      VISION._lostPromptWindow=true;VISION._lostSince=sample.valid?0:now;
      VISION._lostPrompted=false;VISION._lastLostTime=0;
    }
    if(sample.valid){
      if(VISION._lostPrompted&&now-(VISION._lastReadyTime||0)>VISION_LOST_PROMPT_MS){
        if(typeof playAudioEvent==="function")playAudioEvent("pose_ready");
        VISION._lastReadyTime=now;
      }
      VISION._lostSince=0;VISION._lostPrompted=false;
    }else{
      if(!VISION._lostSince)VISION._lostSince=now;
      if(!VISION._lostPrompted&&now-VISION._lostSince>=VISION_LOST_PROMPT_MS&&
         now-(VISION._lastLostTime||0)>VISION_LOST_COOLDOWN_MS){
        if(typeof playAudioEvent==="function")playAudioEvent("pose_lost");
        VISION._lastLostTime=now;VISION._lostPrompted=true;
      }
    }
  }
  if(shouldDraw){
    VISION.lastDraw=now;
    const drawPose=now-(VISION.lastPoseAt||0)<500?VISION.lastPose:null;
    const drawHands=[];
    drawVisionPose(drawPose,drawHands,sample,step.phase);
    const blindCharge=step.phase==="charging"&&VISION.liveControl&&typeof curShot==="function"&&barHiddenFor(curShot());
    const offball=G.state==="lastshot"&&window.AIBALastShotSequence?.waitingForCall();
    visionSetUI(step.phase,offball?"横移摆脱 · 双手举过肩要球":visionPhaseLabel(step,sample),blindCharge?0:step.progress);
    if(visionGameActive()){
      const hint=$("hint");
      if(hint)hint.textContent=step.phase==="charging"?"任一只手快速越过上方出手线":
        step.phase==="release"?"出手!":G.state==="panoramic"?"双手合到腰前蓄力":
        step.phase==="armed"?"双手保持在髋线下方":"双手进入下方蓄力区 0.12 秒";
    }
    document.documentElement.dataset.visionPhase=step.phase;
    document.documentElement.dataset.visionReady=sample.ready?"1":"0";
    document.documentElement.dataset.visionHands=String(sample.handCount||0);
    document.documentElement.dataset.visionCadence=cadence.mode;
  }
}
/* 切换控制模式后要刷新当前这张面板。不能一律走 goDiff——绝杀时刻的开始界面
   也把 G.state 设成 "diff"，直接 goDiff 会把玩家踢到通用难度界面(看起来就是
   "选了体感却跳到三分大赛去了")。按模式分流，各自重渲染自己的面板。 */
function refreshControlPanel(){
  if(G.state!=="diff")return;
  if(G.mode==="lastshot"&&typeof openLastShot==="function"){openLastShot();return;}
  if(typeof goDiff==="function")goDiff(G.mode,true);
}
async function enableVisionControl(event,mode){
  if(event){event.stopPropagation();event.preventDefault();}
  if(!VISION.supported){toast("此浏览器不支持体感控制","#ff8d7a");return;}
  const targetMode=mode==="visionAim"?"visionAim":"vision";
  if(VISION.loading){saveVisionControlPreference(targetMode);return;}
  if(VISION.enabled){
    saveVisionControlPreference(targetMode);
    if(!VISION.aimMode)VISION.faceAim=0;
    refreshControlPanel();
    return;
  }
  saveVisionControlPreference(targetMode);
  VISION.desired=true;VISION.loading=true;visionSyncPreviewVisibility($("visionPreview"));visionSetUI("align","正在启动本地识别",.08);
  try{
    const modelPromise=loadVisionModel();
    VISION.frame.requestedPortrait=visionWantsPortrait();document.documentElement.dataset.visionRequested=VISION.frame.requestedPortrait?"portrait":"landscape";
    const streamPromise=navigator.mediaDevices.getUserMedia({audio:false,video:visionCaptureConstraints()});
    const results=await Promise.all([modelPromise,streamPromise]);VISION.stream=results[1];visionRecordCaptureSettings(VISION.stream);
    const video=$("visionVideo");video.srcObject=VISION.stream;await video.play();visionSyncFrameGeometry(video);
    VISION.enabled=true;VISION.lastSample=null;VISION.lastPose=null;VISION.lastHands=[];VISION.lastPoseAt=0;VISION.lastHandAt=0;VISION.lastDraw=0;VISION.lastVideoTime=-1;VISION.inferAvg=0;VISION.faceAim=0;visionResetTracking(true);resetVisionGesture(VISION.machine);visionSetUI("idle","双手放入下方蓄力框",0);
    cancelAnimationFrame(VISION.raf);VISION.raf=requestAnimationFrame(visionFrame);
    document.documentElement.dataset.visionControl="ready";
    refreshControlPanel();
  }catch(e){
    VISION.desired=false;VISION.enabled=false;if(VISION.stream)VISION.stream.getTracks().forEach(t=>t.stop());VISION.stream=null;
    visionSyncPreviewVisibility($("visionPreview"));visionSetUI("error",e&&e.name==="NotAllowedError"?"摄像头权限未开启":"体感识别启动失败",0);
    document.documentElement.dataset.visionControl="error";toast("体感控制未启动 · 已保留触屏控制","#ff8d7a");
  }finally{VISION.loading=false;}
}
function disableVisionControl(event){
  if(event){event.stopPropagation();event.preventDefault();}
  saveVisionControlPreference("touch");
  suspendVisionControl();
  refreshControlPanel();
}
function suspendVisionControl(){
  VISION.desired=false;VISION.enabled=false;VISION.loading=false;VISION.faceAim=0;hideAimArc();cancelAnimationFrame(VISION.raf);cancelVisionOwnedCharge();
  if(VISION.stream)VISION.stream.getTracks().forEach(t=>t.stop());VISION.stream=null;const video=$("visionVideo");if(video)video.srcObject=null;
  visionResetTracking(true);resetVisionGesture(VISION.machine);VISION.lastSample=null;VISION.lastPose=null;VISION.lastHands=[];VISION.lastPoseAt=0;VISION.lastHandAt=0;VISION.lastDraw=0;VISION.lastVideoTime=-1;VISION.inferAvg=0;$("visionPreview").style.display="none";
  VISION.orientationBlocked=false;document.documentElement.dataset.visionControl="off";delete document.documentElement.dataset.visionPhase;delete document.documentElement.dataset.visionReady;delete document.documentElement.dataset.visionHands;delete document.documentElement.dataset.visionFrame;
}
function visionModeMarkup(){
  const active=VISION.desired||VISION.enabled;
  const aimActive=active&&!!VISION.aimMode;
  const stdActive=active&&!VISION.aimMode;
  restoreVisionControlPreference();
  return `<div class="visionMode"><span class="visionModeLabel"><small>CONTROL MODE</small><b>操作模式</b></span>
    <button class="${active?"":"active"}" onclick="disableVisionControl(event)"><span>触屏控制</span></button>
    <button class="${stdActive?"active":""}" onclick="enableVisionControl(event,'vision')" ${VISION.supported?"":"disabled"}><span>体感控制</span><em class="controlRecommend">推荐</em></button>
    <button class="${aimActive?"active":""}" onclick="enableVisionControl(event,'visionAim')" ${VISION.supported?"":"disabled"}><span>体感瞄准</span><em class="controlRecommend">测试</em></button></div>`;
}
VISION.fold.on=visionFoldLoad();
Object.assign(window,{toggleVisionFold,setVisionFold});
const AIM_ARC_SEGS=20;
let aimArcLine=null,aimArcDots=null,aimTargetRing=null,panoramicAimGuide=null,_aimP0=null;
function hideAimArc(){
  if(aimArcLine)aimArcLine.visible=false;
  if(aimArcDots)aimArcDots.visible=false;
  if(aimTargetRing)aimTargetRing.visible=false;
  if(panoramicAimGuide)panoramicAimGuide.visible=false;
}
function makePanoramicAimGuide(){
  // The first quad marks the landing point. Five optional ticks describe the arc when its screen projection has a visible bend.
  const marks=[1,.26,.39,.52,.65,.78];
  const geometry=new THREE.InstancedBufferGeometry();
  geometry.instanceCount=marks.length;
  geometry.setIndex([0,1,2,2,1,3]);
  geometry.setAttribute("position",new THREE.Float32BufferAttribute([-1,-1,0,1,-1,0,-1,1,0,1,1,0],3));
  geometry.setAttribute("aTime",new THREE.InstancedBufferAttribute(new Float32Array(marks),1));
  const material=new THREE.ShaderMaterial({
    uniforms:{
      uViewport:{value:new THREE.Vector2()},
      uStart:{value:new THREE.Vector3()},
      uLanding:{value:new THREE.Vector3()},
      uLift:{value:1}
    },
    transparent:true,depthWrite:false,toneMapped:false,
    vertexShader:`
      uniform vec2 uViewport;
      uniform vec3 uStart, uLanding;
      uniform float uLift;
      attribute float aTime;
      varying vec2 vPixel;
      varying float vTarget, vOpacity;
      vec4 arcClip(float t){
        vec3 p=mix(uStart,uLanding,t);
        p.y+=uLift*t*(1.0-t);
        return projectionMatrix*modelViewMatrix*vec4(p,1.0);
      }
      vec2 screenPoint(vec4 p){return p.xy/p.w*uViewport*0.5;}
      void main(){
        gl_Position=vec4(2.0,2.0,2.0,1.0);
        vec4 clip=arcClip(aTime);
        if(clip.w<=0.01)return;
        vTarget=step(0.99,aTime);
        vOpacity=1.0;
        vec2 offset;
        if(vTarget>0.5){
          vPixel=position.xy*vec2(12.0,7.0);
          offset=vPixel;
          // Keep the two marks legible just in front of the rim geometry.
          clip.z-=0.0006*clip.w;
        }else{
          float peak=clamp(0.5+(uLanding.y-uStart.y)/(2.0*uLift),0.2,0.85);
          vec4 a=arcClip(0.14), b=arcClip(peak), c=arcClip(0.96), next=arcClip(aTime+0.025);
          if(min(min(a.w,b.w),min(c.w,next.w))<=0.01)return;
          vec2 start=screenPoint(a), apex=screenPoint(b), finish=screenPoint(c);
          vec2 span=finish-start, rise=apex-start;
          float width=max(max(start.x,apex.x),finish.x)-min(min(start.x,apex.x),finish.x);
          float bend=abs(span.x*rise.y-span.y*rise.x)/max(length(span),1.0);
          // An edge-on parabola collapses into a narrow column. Fade out the marks in that view.
          vOpacity=smoothstep(36.0,61.0,width)*smoothstep(10.0,20.0,bend);
          if(vOpacity<0.01)return;
          vec2 tangent=screenPoint(next)-screenPoint(clip);
          tangent/=max(length(tangent),0.01);
          vec2 normal=vec2(-tangent.y,tangent.x);
          vPixel=position.xy*vec2(2.5,4.6);
          offset=tangent*vPixel.x+normal*vPixel.y;
        }
        clip.xy+=offset*(2.0/uViewport)*clip.w;
        gl_Position=clip;
      }`,
    fragmentShader:`
      varying vec2 vPixel;
      varying float vTarget, vOpacity;
      float segmentDistance(vec2 p,vec2 a,vec2 b){
        vec2 v=b-a;
        return length(p-a-v*clamp(dot(p-a,v)/dot(v,v),0.0,1.0));
      }
      void main(){
        vec2 p=abs(vPixel);
        float distance=vTarget>0.5?
          segmentDistance(p,vec2(5.1,0.0),vec2(8.8,3.3)):
          length(vec2(p.x,max(0.0,p.y-2.0)));
        float core=1.0-smoothstep(0.58,1.3,distance);
        float edge=1.0-smoothstep(1.25,2.05,distance);
        vec3 ink=vec3(0.019,0.042,0.063), ice=vec3(0.65,0.91,0.99);
        float alpha=max(edge*0.75,core*0.98);
        gl_FragColor=vec4(mix(ink,ice,core),alpha*vOpacity*(vTarget>0.5?1.0:0.58));
        #include <colorspace_fragment>
      }`
  });
  const mesh=new THREE.Mesh(geometry,material);
  mesh.name="panoramicAimGuide";mesh.frustumCulled=false;mesh.renderOrder=18;
  scene.add(mesh);
  return mesh;
}
function updateAimArc(){
  if(typeof THREE==="undefined"||typeof scene==="undefined"||typeof HOOP==="undefined"||typeof P==="undefined")return;
  const panoramic=G.state==="panoramic";
  const panoVisible=panoramic&&G.running&&!PAUSE.on&&!G.passCatch?.active;
  const offSt=visionOffballState();
  const offIncoming=!!(offSt&&offSt.pass&&!offSt.pass.intercepted);
  const show=VISION.enabled&&VISION.aimMode&&(G.canShoot||G.charging||offIncoming)&&!G.moving&&
    (!panoramic||panoVisible)&&!cosmicShotInFlight();
  if(!show){
    hideAimArc();
    return;
  }
  if(!_aimP0)_aimP0=new THREE.Vector3();
  if(!offIncoming&&typeof ballWorldPos==="function")ballWorldPos(_aimP0);
  else _aimP0.set(P.pos.x,2.05,P.pos.z);
  const dx=HOOP.x-_aimP0.x,dz=HOOP.z-_aimP0.z,dist=Math.max(.5,Math.hypot(dx,dz));
  const yaw=(VISION.faceAim||0)*(Math.PI/4),lat=dist*Math.tan(yaw);
  const tx=HOOP.x+dz/dist*lat,ty=HOOP.y,tz=HOOP.z-dx/dist*lat;
  const shot=typeof curShot==="function"?curShot():null;
  const tf=typeof shotFlightTime==="function"?shotFlightTime(0.78+dist*0.062,G.myStar,shot):0.95;
  if(panoramic){
    hideAimArc();
    if(!panoramicAimGuide)panoramicAimGuide=makePanoramicAimGuide();
    const guide=panoramicAimGuide.material.uniforms;
    guide.uViewport.value.set(innerWidth,innerHeight);
    guide.uStart.value.copy(_aimP0);
    guide.uLanding.value.set(tx,ty,tz);
    guide.uLift.value=4.9*tf*tf;
    panoramicAimGuide.visible=true;
    return;
  }
  if(panoramicAimGuide)panoramicAimGuide.visible=false;
  if(!aimArcLine){
    const g=new THREE.BufferGeometry();
    g.setAttribute("position",new THREE.BufferAttribute(new Float32Array(AIM_ARC_SEGS*2*3),3));
    const m=new THREE.LineBasicMaterial({color:0x9be7ff,transparent:true,opacity:.38,depthWrite:false});
    aimArcLine=new THREE.LineSegments(g,m);
    aimArcLine.name="visionAimArc";aimArcLine.frustumCulled=false;aimArcLine.renderOrder=18;
    scene.add(aimArcLine);

    // Glowing luminous beads along the parabola (especially clear in 5v5 off-ball fast-aim mode!)
    const dg=new THREE.BufferGeometry();
    dg.setAttribute("position",new THREE.BufferAttribute(new Float32Array(AIM_ARC_SEGS*3),3));
    const dm=new THREE.ShaderMaterial({
      uniforms:{uColor:{value:new THREE.Color(0x52f2ff)},uAlpha:{value:0.9}},
      transparent:true,depthWrite:false,blending:THREE.AdditiveBlending,
      vertexShader:`void main(){vec4 mv=modelViewMatrix*vec4(position,1.0);gl_Position=projectionMatrix*mv;gl_PointSize=clamp(165.0/max(1.5,-mv.z),5.0,18.0);}`,
      fragmentShader:`uniform vec3 uColor;uniform float uAlpha;void main(){vec2 p=gl_PointCoord*2.0-1.0;float r2=dot(p,p);if(r2>1.0)discard;float g=exp(-r2*4.5);gl_FragColor=vec4(uColor*g*1.3,g*uAlpha);}`
    });
    aimArcDots=new THREE.Points(dg,dm);
    aimArcDots.name="visionAimDots";aimArcDots.frustumCulled=false;aimArcDots.renderOrder=19;
    scene.add(aimArcDots);

    // Crisp rim-height aim ring so player instantly sees where head-aim lands relative to the basket!
    const rg=new THREE.RingGeometry(0.18,0.29,28);
    rg.rotateX(-Math.PI/2);
    const rm=new THREE.MeshBasicMaterial({color:0x52f2ff,transparent:true,opacity:.85,side:THREE.DoubleSide,depthWrite:false});
    aimTargetRing=new THREE.Mesh(rg,rm);
    aimTargetRing.name="visionAimRing";aimTargetRing.frustumCulled=false;aimTargetRing.renderOrder=19;
    scene.add(aimTargetRing);

  }
  const vx=(tx-_aimP0.x)/tf,vy=(ty-_aimP0.y)/tf+4.9*tf,vz=(tz-_aimP0.z)/tf;
  const arr=aimArcLine.geometry.attributes.position.array;
  const dArr=aimArcDots.geometry.attributes.position.array;
  const bold=!!offSt;
  const lockedOn=Math.abs(lat)<0.34;
  const arcColor=bold?(lockedOn?0x58ff9a:0x4ceaff):0x9be7ff;
  aimArcLine.material.color.setHex(arcColor);
  aimArcLine.material.opacity=bold?.92:.36;
  for(let i=0;i<AIM_ARC_SEGS;i++){
    const t0=tf*(0.05+(i/AIM_ARC_SEGS)*0.90);
    const t1=t0+tf*(bold?.034:.026);
    const x0=_aimP0.x+vx*t0,y0=_aimP0.y+vy*t0-4.9*t0*t0,z0=_aimP0.z+vz*t0;
    const j=i*6;
    arr[j]=x0;arr[j+1]=y0;arr[j+2]=z0;
    arr[j+3]=_aimP0.x+vx*t1;arr[j+4]=_aimP0.y+vy*t1-4.9*t1*t1;arr[j+5]=_aimP0.z+vz*t1;
    dArr[i*3]=x0;dArr[i*3+1]=y0;dArr[i*3+2]=z0;
  }
  aimArcLine.visible=true;
  aimArcLine.geometry.attributes.position.needsUpdate=true;
  aimArcDots.geometry.attributes.position.needsUpdate=true;
  aimArcDots.material.uniforms.uColor.value.setHex(arcColor);
  aimArcDots.material.uniforms.uAlpha.value=bold?.95:.0;
  aimArcDots.visible=bold;
  aimTargetRing.position.set(tx,ty+.03,tz);
  aimTargetRing.material.color.setHex(arcColor);
  aimTargetRing.material.opacity=bold?(lockedOn?.92:.78):0;
  aimTargetRing.visible=bold;
}
window.AIBAVisionAim=Object.freeze({
  active:()=>!!(VISION.enabled&&VISION.aimMode),
  raw:()=>VISION.faceAim||0,
  yawRad:()=>(VISION.enabled&&VISION.aimMode)?(VISION.faceAim||0)*(Math.PI/4):0,
  cinematicYawRad:()=>{
    if(!VISION.enabled||!VISION.aimMode||VISION.orientationBlocked||performance.now()-VISION.lastPoseAt>350)return 0;
    return (visionReadFaceAim(VISION.lastPose)||0)*.18;
  },
  shotLat:(dist)=>(VISION.enabled&&VISION.aimMode)?(dist||6.75)*Math.tan((VISION.faceAim||0)*(Math.PI/4)):0,
  canTurn:()=>visionCanTurnAim(),
  updateArc:updateAimArc,
  updateFromLandmarks:lm=>visionUpdateFaceAim(lm)
});
window.AIBAVisionFold=Object.freeze({
  isOn:()=>!!VISION.fold.on,
  isActive:()=>visionFoldActive(),
  forcedBy:()=>VISION.fold.forcedBy,
  set:on=>setVisionFold(on)
});
addEventListener("pagehide",()=>{if(VISION.stream)VISION.stream.getTracks().forEach(t=>t.stop());});
addEventListener("orientationchange",()=>{if(!VISION.enabled)return;setTimeout(()=>{VISION.lastVideoTime=-1;visionResetTracking(true);resetVisionGesture(VISION.machine);visionSyncFrameGeometry($("visionVideo"));},220);});
