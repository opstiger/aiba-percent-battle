"use strict";

(function(){
  let fatalGraphics=false;
  function showErr(msg){
    let d=document.getElementById("bootErr");
    if(!d){
      d=document.createElement("div");
      d.id="bootErr";
      d.style.cssText="position:fixed;inset:0;z-index:99999;background:#0a0e16;color:#ff9b8a;"+
        "font:13px/1.5 Orbitron,monospace;padding:22px;white-space:pre-wrap;overflow:auto";
      (document.body||document.documentElement).appendChild(d);
    }
    d.textContent="⚠ 出错了(请把这段发给开发者):\n\n"+msg;
  }

  window.addEventListener("error",function(e){
    if(fatalGraphics)return;
    if(e.error?.code==="AIBA_WEBGL2_UNAVAILABLE"){
      fatalGraphics=true;
      showErr(e.error.message);
      return;
    }
    showErr((e.error&&e.error.stack)||e.message||String(e));
  });
  window.addEventListener("unhandledrejection",function(e){
    if(fatalGraphics)return;
    showErr("Promise: "+((e.reason&&e.reason.stack)||e.reason));
  });
  if(typeof THREE==="undefined"){
    fatalGraphics=true;
    showErr("无法加载随游戏提供的 Three.js r187 文件。请刷新页面后重试。");
  }
})();

