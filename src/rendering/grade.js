/* ---------------- 画面合成层(后期) ----------------
   在这一层之前,渲染结果是直接写进画布的:没有曝光曲线、没有暗角、没有泛光,
   也没有任何"远近"的表达。方块美术本身没问题,问题是每个像素都以同样的权重
   摆在观众面前 —— 画面没有主次,所以读起来像"游戏直出"而不是一张宣传图。

   这一层做四件事,都很轻:
     1. 泛光   —— 顶灯、地面灯池、球场白线溢出一点光晕,球馆才有"亮度"而不只是"颜色"
     2. 背景柔化 —— 按真实深度把 16m 以外的东西轻微推虚(看台/横幅墙),主角和中景不动
     3. 调色   —— 一点对比、一点饱和、一点暖调,压住原来那种偏灰偏平的直出感
     4. 暗角   —— 四角压暗,视线自然收到画面中心的主角身上

   ── 三个必须知道的实现约束 ──
   · 场景目标以显示空间 sRGB 写入。GTAO 从同一目标的深度重建近景接触遮蔽。
   · 合成用的是裸 ShaderMaterial,不 include <encodings_fragment>,three 就不会再做一次
     sRGB 编码。调色因此发生在显示空间(sRGB)里,这也是绝大多数游戏调色的做法。
   · 模糊图一张两用:减去阈值是泛光,按深度混合是景深。省掉一整条模糊链。

   开关:URL 加 ?fx=0 关掉整层;控制台 AIBAGrade.set({...}) 可以在线调参(见文件末尾)。 */
(function(){
  "use strict";
  const RT_SVC=window.AIBA&&window.AIBA.runtime&&window.AIBA.runtime.service("rendering:core");
  if(!RT_SVC||typeof THREE==="undefined")return;
  const renderer=RT_SVC.renderer,scene=RT_SVC.scene,camera=RT_SVC.camera;

  const qs=new URLSearchParams(location.search);
  const FORCED=qs.get("fx");
  const COARSE=(()=>{try{return typeof matchMedia==="function"&&matchMedia("(pointer:coarse)").matches;}catch(e){return false;}})();
  const WEAK=(navigator.deviceMemory||4)<=2||qs.get("quality")==="low";
  const BLUR_SHIFT=3;
  // Mobile uses the depth-aware lens and venue atmosphere without the full color and bloom chain.
  const FX_MODE=FORCED==="0"?"off":FORCED==="full"||FORCED==="1"||(!WEAK&&!COARSE)?"full":"off";
  const FULL=FX_MODE==="full";

  /* 调参入口。想更亮/更暗、更虚/更实,改这里就够了,不用碰 shader。

     两套配方,不是一套。室内是唯一有顶灯和"暗部"的场景,能吃得下强对比和深暗角;
     户外的天空是一整片没有纹理的渐变,同样的暗角会在天上画出一道看得见的椭圆边
     —— 那不是电影感,那是穿帮。所以户外整体减半。 */
  const LOOKS={
    indoor:{
      exposure:1.00,contrast:1.18,saturation:1.055,lift:-.009,
      highlightsOnly:true,
      warmR:1.012,warmG:1.0,warmB:0.980,
      /* 0.80→0.84(验收要求 bloom 阈值至少 .84)。
         阈值越低越多东西发光:0.80 时球场白线已经在吃泛光,
         再叠加这次 +9.3% 的曝光提升,白线会整条发光、灯池边缘也会起晕。
         抬到 .84 正好把白线和灯池挡在阈值下面 —— 亮度提上去,泛光不跟着走。 */
      /* strength 0.26→0.22(验收要求 ≤0.22)。
         六机位消融显示 bloom 是白斑的**放大器**:同一块清漆高光,
         开后期时最大连通块 28414,关掉后期只剩 3585 —— 差 8 倍。
         阈值已抬到 .84,白线本身进不来;这里再把强度压一档,
         让清漆高光"发光"但不"糊成一块白板"。 */
      bloomThreshold:.87,bloomStrength:.36,
      vignette:0.23,dof:0.39,dofNear:12,dofFar:39
    },
    outdoor:{
      exposure:1.00,highlightsOnly:false,
      contrast:1.06,saturation:1.03,lift:-0.002,
      warmR:1.0,warmG:1.0,warmB:1.0,
      bloomThreshold:0.84,bloomStrength:0.26,
      vignette:0.16,dof:0.39,dofNear:19,dofFar:59
    },
    flowerCourt:{
      exposure:1.00,contrast:1.075,saturation:1.035,lift:-.004,
      warmR:1.005,warmG:1.0,warmB:.99,
      bloomThreshold:.88,bloomStrength:.29,highlightsOnly:true,
      vignette:.12,dof:.39,dofNear:19,dofFar:59
    },
    rainforest:{
      exposure:1.015,contrast:1.065,saturation:1.025,lift:0,
      warmR:1.018,warmG:1.002,warmB:.98,
      bloomThreshold:.84,bloomStrength:.33,highlightsOnly:true,
      vignette:.13,dof:.42,dofNear:15,dofFar:49
    },
    lunarCrater:{
      exposure:1.00,contrast:1.12,saturation:1.015,lift:-.004,
      warmR:1.005,warmG:1.0,warmB:1.008,
      bloomThreshold:.90,bloomStrength:.31,highlightsOnly:true,
      vignette:.15,dof:0.42,dofNear:16,dofFar:52
    },
    walkingCastle:{
      exposure:.995,contrast:1.09,saturation:.94,lift:0.004,
      warmR:1.008,warmG:1.002,warmB:.994,bloomThreshold:.88,bloomStrength:.18,
      highlightsOnly:true,vignette:.12,dof:.34,dofNear:24,dofFar:115
    },
    medCliff:{
      exposure:0.96,contrast:1.05,saturation:0.94,lift:-.004,
      warmR:1.004,warmG:1.0,warmB:.996,
      bloomThreshold:.96,bloomStrength:.12,highlightsOnly:true,
      vignette:.10,dof:0.14,dofNear:28,dofFar:95
    },
    theater90s:{
      exposure:0.90,contrast:1.04,saturation:0.88,lift:0.018,
      highlightsOnly:true,
      warmR:1.020,warmG:1.003,warmB:0.974,
      bloomThreshold:0.84,bloomStrength:0.26,
      vignette:0.30,dof:0.36,dofNear:11,dofFar:32
    },
    /* 真实球馆/转播观感。和 indoor 是**相反**的两个方向,不是强弱之分:
         indoor —— 舞台聚光:压暗角、拉对比,把主体从暗背景里抠出来。
                   v2.20 实主角/观众亮度比 2.5,那是舞台灯的比例。
         arena  —— 球馆照明:整体提亮、对比压平、暗角几乎去掉,
                   看台和广告板重新有细节,接近转播机位看到的样子。
       哪个更好是审美选择,不是技术对错,所以两个都留着:?look=arena 切。 */
    arena:{
      exposure:1.12,highlightsOnly:false,
      /* contrast 1.04→1.14、lift 由正转负。原来为了"去舞台感"把对比压得太狠,
         结果是整幅发灰、主体也跟着糊 —— 那不是真实球馆,那是没调色的 RAW。
         真实转播画面的对比只比电影感略低一点,暗部依然要压得住。
         所以这里只退到 1.14(indoor 是 1.16),把"平"还回去,
         同时保留 arena 的低饱和、弱暗角、中性色温 —— 那些才是区分两种影调的地方。 */
      contrast:1.14,saturation:1.02,lift:-0.003,
      warmR:1.0,warmG:1.0,warmB:1.0,
      bloomThreshold:0.84,bloomStrength:0.22,
      vignette:0.14,dof:0.35,dofNear:20,dofFar:58
    }
  };
  const P={
    enabled:FORCED!=="0",
    exposure:1.0,        // 总体曝光
    contrast:1.16,       // 对比,>1 拉开明暗
    saturation:1.06,     // 饱和,>1 更艳(不要超过 1.15,方块色本来就纯)
    lift:-0.006,         // 黑位,负值压黑
    shadowKeep:0.32,     // 暗部保留多少对比(0=暗部完全不加对比,1=线性)
    toeEnd:0.26,         // toe 作用到多亮为止
    warmR:1.012,warmG:1.0,warmB:0.980,   // 暖调:抬红压蓝
    bloomThreshold:0.74, // 泛光阈值,越低越多东西发光(压到 .68 以下球场白线会整条发光)
    bloomStrength:0.40,  // 泛光强度
    vignette:0.40,       // 暗角深度
    /* 起点压到 .28:落点靠中心,衰减跨度更长,边界才不会在平坦的大面积上"画出一道线" */
    vignetteInner:0.28,  // 暗角起点(0=中心)
    vignetteOuter:1.16,  // 暗角终点
    dof:0.45,            // 背景柔化强度(0 关闭)
    dofNear:16,          // 米:比这近的完全清晰
    dofFar:46,           // 米:比这远的柔化拉满
    blurSpread:1.0       // 模糊半径倍率
  };
  let lookLocked=false;  // 手动 AIBAGrade.set() 之后就不再被场景切换覆盖
  /* ?look=arena / ?look=indoor / ?look=outdoor 强制指定影调,用于现场 A/B。
     必须在 lookLocked 判断**之前**处理:手动 AIBAGrade.set() 之后锁住是为了
     不让切场景时覆盖手调值,但 URL 是明确的外部指令,优先级更高。 */
  const LOOK_FORCE=(()=>{
    try{return new URLSearchParams(location.search).get("look")||"";}catch(e){return "";}
  })();
  const modernLook={
    indoor:{ao:.48,saturation:1.08,contrast:1.018},
    theater90s:{ao:.40,saturation:1.07,contrast:1.035},
    walkingCastle:{ao:.42,saturation:1.06,contrast:1.02},
    flowerCourt:{ao:.34,saturation:1.105,contrast:1.024}
  };
  function applyLook(){
    if(LOOK_FORCE&&LOOKS[LOOK_FORCE]){Object.assign(P,LOOKS[LOOK_FORCE]);return;}
    if(lookLocked)return;
    const sceneLook=document.documentElement.dataset.scenePreset||"indoor";
    const look=LOOKS[sceneLook]||LOOKS.outdoor;
    const edit=modernLook[sceneLook];
    Object.assign(P,look);
    if(edit){
      P.contrast=look.contrast*edit.contrast;
      P.saturation=look.saturation*edit.saturation;
    }
  }

  const hasDepth=renderer.capabilities.isWebGL2;

  const quadGeo=new THREE.PlaneGeometry(2,2);
  const fsCam=new THREE.OrthographicCamera(-1,1,1,-1,0,1);
  const fsScene=new THREE.Scene();
  const quad=new THREE.Mesh(quadGeo,null);
  quad.frustumCulled=false;fsScene.add(quad);

  const VERT=`varying vec2 vUv;void main(){vUv=uv;gl_Position=vec4(position.xy,0.0,1.0);}`;

  /* 5 抽样高斯(等价 9 抽样,靠线性采样合并),分横竖两遍 */
  const blurMat=new THREE.ShaderMaterial({
    uniforms:{tDiffuse:{value:null},dir:{value:new THREE.Vector2()},highlightCut:{value:0}},
    vertexShader:VERT,
    fragmentShader:`
      uniform sampler2D tDiffuse;
      uniform vec2 dir;
      uniform float highlightCut;
      varying vec2 vUv;
      vec4 sampleBlur(vec2 uv){
        vec4 sampleColor=texture2D(tDiffuse,uv);
        if(highlightCut>0.0){
          // Pack a display-space highlight mask beside the unfiltered color.
          // The second blur pass carries both without another render target.
          float peak=max(sampleColor.r,max(sampleColor.g,sampleColor.b));
          float luminance=dot(sampleColor.rgb,vec3(.2126,.7152,.0722));
          float brightness=mix(luminance,peak,.46);
          sampleColor.a=smoothstep(highlightCut-.028,highlightCut+.085,brightness)
            *clamp((brightness-highlightCut+.028)*4.5,0.0,1.0);
        }
        return sampleColor;
      }
      void main(){
        vec4 s=sampleBlur(vUv)*0.227027;
        s+=sampleBlur(vUv+dir*1.3846154)*0.3162162;
        s+=sampleBlur(vUv-dir*1.3846154)*0.3162162;
        s+=sampleBlur(vUv+dir*3.2307692)*0.0702703;
        s+=sampleBlur(vUv-dir*3.2307692)*0.0702703;
        gl_FragColor=s;
      }`,
    depthTest:false,depthWrite:false
  });

  const focusMat=new THREE.ShaderMaterial({
    uniforms:{
      tScene:{value:null},tDepth:{value:null},tFoliage:{value:null},camNear:{value:0.1},camFar:{value:160},
      clearRange:{value:new THREE.Vector2()},radius:{value:new THREE.Vector2()},foreground:{value:0}
    },
    vertexShader:VERT,
    fragmentShader:`
      uniform sampler2D tScene,tDepth,tFoliage;
      uniform float camNear,camFar;
      uniform vec2 clearRange,radius;
      uniform float foreground;
      varying vec2 vUv;
      float linearDepth(float z){return camNear*camFar/mix(camFar,camNear,z);}
      float depthAt(vec2 uv){return linearDepth(texture2D(tDepth,uv).r);}
      float plantAt(vec2 uv,float depth){
        float leaves=linearDepth(texture2D(tFoliage,uv).r);
        return (1.0-smoothstep(.010+depth*.008,.036+depth*.025,abs(leaves-depth)))*
          (1.0-step(camFar*.97,leaves));
      }
      float lensRadius(float depth){
        float focus=1.0/clearRange.y;
        float radius=clamp((1.0/max(camNear,depth)-focus)/(1.0/clearRange.x-focus),0.0,1.0);
        return pow(radius,.73);
      }
      vec4 scatterNear(float depth){
        float leaf=plantAt(vUv,depth);
        float center=leaf*lensRadius(depth);
        // Player, ball and other near opaque surfaces retain their original color and edges.
        if(leaf<.007&&depth<clearRange.y)return vec4(0.0);
        vec3 source=texture2D(tScene,vUv).rgb,nearSum=source*center*.65,farSum=vec3(0.0);
        float nearWeight=center*.65,farWeight=0.0;
        for(int i=0;i<18;i++){
          float angle=float(i)*2.399963;
          float ring=sqrt((float(i)+.55)/18.0);
          float dst=ring*mix(.48,1.0,center);
          vec2 uv=vUv+vec2(cos(angle),sin(angle))*radius*dst;
          float tap=depthAt(uv),tapLeaf=plantAt(uv,tap),tapSize=lensRadius(tap);
          float kernel=1.0-smoothstep(tapSize*.60,tapSize+.075,dst);
          float front=1.0-smoothstep(depth+.08,depth+.34,tap);
          float weight=tapLeaf*tapSize*kernel*mix(front,1.0,leaf);
          float background=(1.0-tapLeaf)*smoothstep(depth-.1,depth+.05,tap);
          vec3 c=texture2D(tScene,uv).rgb;
          nearSum+=c*weight;nearWeight+=weight;
          farSum+=c*background;farWeight+=background;
        }
        float coverage=clamp(nearWeight/(2.0+8.0*center),0.0,1.0);
        float amount=max(center*.98,smoothstep(0.0,.57,coverage)*.57);
        if(amount<.001)return vec4(0.0);
        vec3 background=mix(source,farSum/max(.001,farWeight),center*smoothstep(.15,1.9,farWeight));
        vec3 color=mix(background,nearSum/max(.001,nearWeight),max(coverage,center*.69));
        return vec4(color*amount,amount);
      }
      void main(){
        float depth=depthAt(vUv),blur=smoothstep(clearRange.x,clearRange.y,depth);
        if(foreground>1.5){gl_FragColor=scatterNear(depth);return;}
        float mask=smoothstep(clearRange.x-1.6,clearRange.x+2.4,depth);
        if(foreground>.5)blur=mask=1.0-smoothstep(clearRange.x,clearRange.y,depth);
        if(mask<.002){gl_FragColor=vec4(0.0);return;}
        vec3 color=texture2D(tScene,vUv).rgb*.85;
        float weight=.85;
        float reject=max(clearRange.x-.8,depth-max(2.5,depth*.16));
        vec2 spread=radius*mix(.35,1.0,blur);
        for(int i=0;i<18;i++){
          float angle=float(i)*2.399963;
          float r=sqrt((float(i)+.55)/18.0);
          vec2 uv=vUv+vec2(cos(angle),sin(angle))*spread*r;
          float tap=depthAt(uv);
          // Strict bilateral depth rejection prevents foreground silhouettes or dark trees from bleeding into sky.
          float w=foreground>.5?1.0-smoothstep(clearRange.x,clearRange.y,tap):
            smoothstep(reject-1.0,reject+1.5,tap)*(1.0-smoothstep(depth*1.25+6.0,depth*1.65+18.0,tap)*.82);
          color+=texture2D(tScene,uv).rgb*w;
          weight+=w;
        }
        // Premultiply coverage so bilinear upsampling can't drag a sharply focused foreground into the blur.
        gl_FragColor=vec4(color/weight*mask,mask);
      }`,
    depthTest:false,depthWrite:false
  });

  const aoEnabled=FULL&&hasDepth&&!WEAK&&!COARSE&&renderer.extensions.has("EXT_color_buffer_float");
  let gtao=null,gtaoDepth=null,gtaoForFrame=false,gtaoFailed=false;

  const compMat=new THREE.ShaderMaterial({
    defines:FULL&&!COARSE&&!WEAK?{DESKTOP_FILM:1}:{},
    uniforms:{
      tScene:{value:null},tBlur:{value:null},tDepth:{value:null},tFocus:{value:null},
      tVenueAir:{value:null},useVenueAir:{value:0},airStart:{value:15},airEnd:{value:30},
      tAO:{value:null},aoStrength:{value:0},
      tFoliage:{value:null},forestGrade:{value:0},meadowGrade:{value:0},meadowGold:{value:0},
      lunarGrade:{value:0},arenaGrade:{value:0},castleVenue:{value:0},castleGrade:{value:0},hasSceneDepth:{value:0},gradeTime:{value:0},
      phantomGlitch:{value:0},
      texelSize:{value:new THREE.Vector2(1/1280,1/720)},sunScreen:{value:new THREE.Vector3(.5,.2,0)},
      useDepth:{value:0},camNear:{value:0.1},camFar:{value:120},
      exposure:{value:1},contrast:{value:1},saturation:{value:1},lift:{value:0},
      warm:{value:new THREE.Vector3(1,1,1)},
      bloomThreshold:{value:.7},bloomStrength:{value:.35},highlightsOnly:{value:0},
      shadowKeep:{value:.32},toeEnd:{value:.26},
      vigStrength:{value:.3},vigInner:{value:.45},vigOuter:{value:1.1},aspect:{value:1},
      dofStrength:{value:.4},dofNear:{value:16},dofFar:{value:46},dofForeground:{value:0},dofNearCoverage:{value:0},
      cinematicBokeh:{value:0}
    },
    vertexShader:VERT,
    fragmentShader:`
      uniform sampler2D tScene,tBlur,tDepth,tFocus,tVenueAir,tFoliage,tAO;
      uniform float aoStrength;
      uniform float forestGrade,meadowGrade,meadowGold,lunarGrade,arenaGrade,castleVenue,castleGrade,hasSceneDepth,gradeTime,phantomGlitch;
      uniform vec2 texelSize;
      uniform vec3 sunScreen;
      uniform float useDepth,useVenueAir,airStart,airEnd,camNear,camFar;
      uniform float exposure,contrast,saturation,lift;
      uniform vec3 warm;
      uniform float bloomThreshold,bloomStrength,highlightsOnly;
      uniform float shadowKeep,toeEnd;
      uniform float vigStrength,vigInner,vigOuter,aspect;
      uniform float dofStrength,dofNear,dofFar,dofForeground,dofNearCoverage,cinematicBokeh;
      varying vec2 vUv;
      float luma(vec3 c){return dot(c,vec3(0.2126,0.7152,0.0722));}
      float linearDepthAt(vec2 uv){
        float z=texture2D(tDepth,uv).x*2.0-1.0;
        return 2.0*camNear*camFar/(camFar+camNear-z*(camFar-camNear));
      }
      float gHash2(vec2 p){return fract(sin(dot(p,vec2(127.1,311.7)))*43758.5453);}
      void main(){
        // Gengar Haunted Phone Glitch: intermittent CRT scanline tears, macroblock pixel stutter, & Confuse Ray screen sway!
        vec2 uv=vUv;
        float pg=clamp(phantomGlitch,0.0,1.0);
        float pgBurst=0.0,pgBlock=0.0,pgSnow=0.0;
        if(pg>0.01){
          float tick=floor(gradeTime*5.5);
          float pulseGate=smoothstep(0.74,0.96,sin(gradeTime*0.95)*0.5+0.5*sin(gradeTime*2.1+1.1));
          pgBurst=pg*(0.16+0.84*pulseGate);
          // Subtle Confuse Ray gentle sway
          uv.x+=sin(gradeTime*1.55)*0.0042*pg+sin(gradeTime*3.6)*0.0012*pgBurst;
          uv.y+=cos(gradeTime*1.25)*0.0018*pg;
          // Rare, subtle horizontal scanline tear
          float row=floor(uv.y*28.0+sin(gradeTime*2.2)*1.5);
          float rRand=gHash2(vec2(row,tick));
          float tear=step(0.93-0.06*pgBurst,rRand);
          uv.x+=(rRand-0.5)*0.022*tear*pgBurst;
          // Rare subtle macroblock pixelation
          vec2 blk=floor(uv*vec2(24.0,15.0));
          float bRand=gHash2(blk+tick*0.17);
          pgBlock=step(0.95-0.07*pgBurst,bRand)*pgBurst;
          if(pgBlock>0.01){
            uv=mix(uv,floor(uv*vec2(54.0,32.0))/vec2(54.0,32.0),pgBlock*0.60);
            pgSnow=gHash2(floor(uv*180.0)+tick)*pgBlock;
          }
          uv=clamp(uv,vec2(0.001),vec2(0.999));
        }
        // Subtle 35mm cinema lens radial chromatic aberration + haunted RGB split.
        vec2 fromCenter=uv-0.5;
        float edgeDist=length(fromCenter);
        float caMult=(forestGrade>.5||meadowGrade>.5||lunarGrade>.5)?1.0:(arenaGrade>.5?.55:.35);
        vec2 caOffset=fromCenter*smoothstep(.32,.72,edgeDist)*texelSize*1.35*caMult+vec2(0.0045*pgBurst,0.0);
        vec3 base=vec3(
          texture2D(tScene,uv+caOffset).r,
          texture2D(tScene,uv).g,
          texture2D(tScene,uv-caOffset).b
        );
        if(pg>0.02){
          // Confuse Ray double-image ghosting on the court & hoop
          vec3 ghost=texture2D(tScene,clamp(uv+vec2(0.012*sin(gradeTime*3.1)*pg,0.004*cos(gradeTime*2.3)*pg),0.001,0.999)).rgb;
          base=mix(base,ghost,0.24*pgBurst);
        }
        vec4 blurSample=texture2D(tBlur,uv);
        vec3 blur=blurSample.rgb;

        /* 背景柔化:按真实深度,不是按半径 —— 按半径糊会把边角的主角也糊掉 */
        float coc=0.0;
        float lin=0.0;
        if(hasSceneDepth>0.5||useDepth>0.5||useVenueAir>0.5){
          lin=linearDepthAt(vUv);
        }
        if(useDepth>0.5||useVenueAir>0.5){
          float blurAmount=smoothstep(dofNear,dofFar,lin);
          coc=mix(blurAmount,1.0-blurAmount,clamp(dofForeground,0.0,1.0))*dofStrength*useDepth;
        }
        vec3 col=base;
        if(aoStrength>0.0){
          float nearWeight=1.0-smoothstep(9.0,23.0,lin);
          col*=1.0-(1.0-clamp(texture2D(tAO,vUv).r,0.0,1.0))*aoStrength*nearWeight;
        }
        if(coc>.001||dofNearCoverage>.5){
          vec4 lens=texture2D(tFocus,vUv);
          float amount=coc;
          if(dofNearCoverage>.5){
            float plantZ=texture2D(tFoliage,vUv).r;
            float plant=camNear*camFar/mix(camFar,camNear,plantZ);
            float visible=1.0-smoothstep(.015+lin*.008,.064+lin*.026,abs(plant-lin));
            // Restrict foreground bokeh strictly to near foliage (< dofFar) so it never bleeds onto the hoop or pole.
            float nearOnly=1.0-smoothstep(dofFar-.35,dofFar+.25,lin);
            amount=dofStrength*visible*nearOnly;
          }
          col=mix(base,lens.rgb/max(.001,lens.a),lens.a*amount);
        }

        // Screen-Space Micro-SSAO (Depth Cavity & Contact Shadow): grounds shoes on turf/hardwood/regolith, balls on rack & metal struts.
        if((hasSceneDepth>0.5||useDepth>0.5||useVenueAir>0.5)&&lin>0.3&&lin<36.0){
          vec2 step1=texelSize*2.4,step2=texelSize*5.8;
          float dL=linearDepthAt(vUv-vec2(step1.x,0.0)),dR=linearDepthAt(vUv+vec2(step1.x,0.0));
          float dU=linearDepthAt(vUv-vec2(0.0,step1.y)),dD=linearDepthAt(vUv+vec2(0.0,step1.y));
          float dU2=linearDepthAt(vUv-vec2(0.0,step2.y)),dD2=linearDepthAt(vUv+vec2(0.0,step2.y));
          float occ=0.0;
          float tol=.008+lin*.012,cap=.34+lin*.042;
          occ+=smoothstep(tol,tol+.08,lin-dL)*(1.0-smoothstep(cap,cap*1.8,lin-dL));
          occ+=smoothstep(tol,tol+.08,lin-dR)*(1.0-smoothstep(cap,cap*1.8,lin-dR));
          occ+=smoothstep(tol,tol+.08,lin-dU)*(1.0-smoothstep(cap,cap*1.8,lin-dU));
          occ+=smoothstep(tol,tol+.08,lin-dD)*(1.0-smoothstep(cap,cap*1.8,lin-dD));
          occ+=.68*smoothstep(tol*1.4,tol+.14,lin-dD2)*(1.0-smoothstep(cap*1.2,cap*2.2,lin-dD2));
          occ+=.48*smoothstep(tol*1.4,tol+.14,lin-dU2)*(1.0-smoothstep(cap*1.2,cap*2.2,lin-dU2));
          float aoFade=1.0-smoothstep(20.0,36.0,lin);
          float aoMult=meadowGrade>.5?.115:(forestGrade>.5?.115:.095);
          // Prevent screen-space depth SSAO from drawing dark outlines around individual 3D grass blades on the meadow turf!
          float meadowTurfMask=meadowGrade*smoothstep(.010,.052,base.g-max(base.r*.88,base.b*1.08));
          float ao=clamp(occ*aoMult*aoFade*(1.0-meadowTurfMask*.88),0.0,.36);
          col*=1.0-ao;
        }

        // Systemic 3A Multi-Zone Optical Depth-of-Field (Near Edge Macro Blur + Focal Plane Clarity + Far Bokeh & Specular Discs)
        // Works across ALL venues and ALL camera modes while preserving tack-sharp player, hands, ball & hoop!
        if(hasSceneDepth>0.5&&lin>0.2){
          // 1) Focal Plane Micro-Clarity (1.8m..17.5m): subtle local contrast pop on the active court & player/hoop plane.
          float inFocusPlane=smoothstep(1.4,2.8,lin)*(1.0-smoothstep(15.5,21.5,lin));
          vec3 detailDiff=col-blur;
          col+=detailDiff*inFocusPlane*0.14;

          // 2) Near-Lens Peripheral Macro Defocus (< 1.28m near outer frame edges, protecting FP hands at center).
          float nearPeripheral=smoothstep(0.24,0.58,edgeDist)*(1.0-smoothstep(0.45,1.28,lin));
          // 3) Far-Field Optical Bokeh (> 20.5m): progressive depth-guarded Golden-Angle disc blur + specular bokeh highlight boost.
          // From the castle replay camera the armor is still the subject at 100m and beyond.
          float farStart=castleVenue>.5?96.0:(meadowGrade>.5?23.0:(forestGrade>.5?18.5:(lunarGrade>.5?22.0:20.0)));
          farStart=mix(farStart,farStart*0.72,cinematicBokeh);
          float farSpan=castleVenue>.5?95.0:(meadowGrade>.5?52.0:(forestGrade>.5?34.0:(lunarGrade>.5?54.0:44.0)));
          float farCoC=smoothstep(farStart,farStart+farSpan,lin)*(1.0-coc*0.75);
          float farStrength=castleVenue>.5?.42:(meadowGrade>.5?.52:(forestGrade>.5?.56:.44));
          farStrength=min(0.84,farStrength+cinematicBokeh*0.28);
          float sysCoC=clamp(max(nearPeripheral*.48,farCoC*farStrength),0.0,.82);
          if(sysCoC>0.015){
            vec2 bRad=texelSize*mix(2.4,11.2+cinematicBokeh*3.8,sysCoC);
            vec3 bSum=col*0.42;
            float bW=0.42;
            #ifdef DESKTOP_FILM
            const int BOK_TAPS=12;
            #else
            const int BOK_TAPS=8;
            #endif
            for(int k=0;k<BOK_TAPS;k++){
              float a=float(k)*2.399963;
              float r=sqrt((float(k)+0.5)/float(BOK_TAPS));
              vec2 suv=vUv+vec2(cos(a),sin(a))*bRad*r;
              float sLin=linearDepthAt(suv);
              // Depth guard: never bleed a sharp foreground player/hoop (< farStart-3m) into the far bokeh!
              float dGuard=nearPeripheral>0.05?1.0:smoothstep(farStart-4.0,farStart+1.0,sLin);
              vec3 sCol=texture2D(tScene,suv).rgb;
              float sLum=luma(sCol);
              // Optical specular bokeh disc weighting: bright arena lightboxes, fireflies & sparks bloom into creamy circular discs
              float hiWeight=1.0+(2.6+cinematicBokeh*1.4)*pow(max(0.0,sLum-0.50),2.0);
              float w=dGuard*hiWeight;
              bSum+=sCol*w;
              bW+=w;
            }
            vec3 discBokeh=mix(bSum/max(0.001,bW),blur,sysCoC*0.28);
            col=mix(col,discBokeh,sysCoC);
          }
        }

        float haloLum=luma(blur);
        if(highlightsOnly>.5){
          // Chroma-preserving selective highlight bloom under AgX
          vec3 bloomTint=mix(vec3(haloLum),blur,1.16);
          col+=max(bloomTint,0.0)*blurSample.a*bloomStrength;
        }else{
          #ifdef DESKTOP_FILM
          float knee=.11;
          float transition=clamp(haloLum-bloomThreshold+knee,0.0,2.0*knee);
          float bright=max(haloLum-bloomThreshold,transition*transition/(4.0*knee));
          vec3 bloomCol=mix(vec3(haloLum),blur,1.14);
          col+=max(bloomCol,0.0)*(bright/max(haloLum,.001))*bloomStrength;
          #else
          col+=max(blur-bloomThreshold,0.0)*bloomStrength;
          #endif
        }
        #ifdef DESKTOP_FILM
        // Broad local contrast across midtones, limited at silhouettes.
        float localLum=luma(col);
        float middle=smoothstep(.08,.32,localLum)*(1.0-smoothstep(.62,.90,localLum));
        col*=1.0+middle*clamp((localLum-haloLum)*.38,-.075,.085);
        #endif
        if(useVenueAir>0.5){
          // 4-tap tent filter prevents 4x4 block jaggedness along distant tree-to-sky depth discontinuities.
          vec2 airOff=texelSize*1.25;
          vec4 air=(
            texture2D(tVenueAir,vUv+vec2(-airOff.x,-airOff.y))+
            texture2D(tVenueAir,vUv+vec2( airOff.x,-airOff.y))+
            texture2D(tVenueAir,vUv+vec2(-airOff.x, airOff.y))+
            texture2D(tVenueAir,vUv+vec2( airOff.x, airOff.y))
          )*.25;
          float minAir=forestGrade>.5?.07:0.0;
          float airWeight=mix(minAir,1.0,smoothstep(airStart,airEnd,lin));
          col=mix(col,air.rgb,air.a*airWeight);
        }

        col*=exposure;
        /* 对比要带一段 toe。围绕 0.5 线性拉开会把整个暗部推进纯黑 —— 实测顶棚桁架
           就是这么消失的(画面上部近黑 0% → 47%,而灯光本身一点问题都没有)。
           这里按原始亮度调制对比强度:越暗施加得越少,暗部保住层次,
           中间调和高光照常拉开。整体抬黑位(lift)不行,那会连地板一起洗白。 */
        vec3 graded=(col-0.5)*contrast+0.5+lift;
        col=mix(col,graded,mix(shadowKeep,1.0,smoothstep(0.0,toeEnd,luma(col))));
        col=mix(vec3(luma(col)),col,saturation);
        col*=warm;
        if(castleGrade>.5){
          float lum=luma(col);
          float shade=1.0-smoothstep(.07,.49,lum);
          float sunlit=smoothstep(.38,.92,lum);
          col*=mix(vec3(1.0),vec3(.93,.99,1.055),shade)*
               mix(vec3(1.0),vec3(1.025,1.007,.975),sunlit);
        }
        // Unified Filmic LUT + Gamut Harmony + Micro-Grain so characters, balls, hoops & landscape share ONE camera lens.
        if(forestGrade>.5||meadowGrade>.5||lunarGrade>.5||arenaGrade>.5||castleGrade>.5){
          float lum=luma(col);
          float cMax=max(col.r,max(col.g,col.b)),cMin=min(col.r,min(col.g,col.b));
          float sat=(cMax-cMin)/max(.001,cMax);
          // Soft gamut compression tames overly-vivid digital primaries (bright jerseys/hats/balls) into filmic harmony.
          float overSat=smoothstep(.42,.92,sat);
          float gamutWeight=forestGrade>.5?.52:(meadowGrade>.5?.38:(castleGrade>.5?.36:(lunarGrade>.5?.35:.25)));
          col=mix(col,mix(vec3(lum),col,.80),overSat*gamutWeight);
          float shade=1.0-smoothstep(.04,.44,lum);
          float mid=smoothstep(.10,.45,lum)*(1.0-smoothstep(.55,.92,lum));
          float sun=smoothstep(.30,.88,lum);
          if(forestGrade>.5){
            // Rainforest CineStill Emerald-Amber LUT + subtle humid near-air integration.
            float nearHaze=smoothstep(6.0,28.0,lin)*.044;
            col=mix(col,vec3(.58,.58,.41),nearHaze);
            // Optical light-wrap: warm sunlit canopy/mist bleeds softly around dark foreground silhouettes (player/hoop).
            float wrapMask=clamp(luma(blur)-lum,0.0,1.0)*smoothstep(1.0,16.0,lin);
            col+=blur*vec3(.30,.25,.14)*wrapMask;
            vec3 cooled=col*(1.0-.09*shade)+vec3(.004,.012,.009)*shade;
            vec3 midTint=cooled*mix(vec3(1.0),vec3(1.018,1.006,.932),mid*.64);
            vec3 warmed=midTint*mix(vec3(1.0),vec3(1.058,1.012,.912),sun);
            col=mix(warmed,warmed/(.90+.18*max(0.0,lum)),sun*.44);
          }else if(meadowGrade>.5){
            // Tian Shan Alpine Meadow Kodak-Natural LUT + in-court atmospheric light-wrap & aerial veiling glare.
            float alpineHaze=smoothstep(6.0,38.0,lin)*.067;
            vec3 hazeTone=mix(vec3(.58,.65,.70),vec3(.84,.72,.56),meadowGold);
            col=mix(col,hazeTone,alpineHaze);
            // Optical light-wrap: bright sky & Tyndall mist wraps softly around player shoulders, ball rack & timber hoop.
            float wrapMask=clamp(luma(blur)-lum,0.0,1.0)*smoothstep(1.0,18.0,lin);
            col+=blur*mix(vec3(.12,.14,.18),vec3(.25,.17,.09),meadowGold)*wrapMask;
            vec3 shadowTint=mix(vec3(-.004,.005,.014),vec3(.008,.003,-.003),meadowGold);
            vec3 hiTint=mix(vec3(1.028,1.008,.962),vec3(1.075,1.005,.900),meadowGold);
            vec3 midWarm=mix(vec3(1.006,1.002,.982),vec3(1.040,1.002,.936),meadowGold);
            vec3 toned=col+shadowTint*shade;
            toned*=mix(vec3(1.0),midWarm,mid*.58);
            toned*=mix(vec3(1.0),hiTint,sun*.75);
            col=mix(toned,toned/(.92+.15*max(0.0,lum)),sun*.38);
          }else if(lunarGrade>.5){
            // Apollo 70mm Hasselblad Ektachrome Neutral-Titanium & Earthshine LUT + Electrostatic Regolith Horizon Veil.
            float onSurface=1.0-step(camFar*.94,lin);
            float lunarHaze=smoothstep(24.0,110.0,lin)*onSurface*.043;
            col=mix(col,vec3(.52,.56,.63),lunarHaze);
            // Optical vacuum solar light-wrap: bright sunlit regolith & brushed titanium bleeds softly onto dark silhouettes.
            float wrapMask=clamp(luma(blur)-lum,0.0,1.0)*smoothstep(1.0,20.0,lin);
            col+=blur*vec3(.13,.16,.21)*wrapMask;
            // Subtle Earthshine shadow depth + neutral aerospace titanium midtones + smooth Apollo solar highlight shoulder (protects FP hands).
            vec3 earthShadow=col*(1.0-.04*shade)+vec3(.002,.006,.014)*shade;
            vec3 tiMid=earthShadow*mix(vec3(1.0),vec3(.998,1.000,1.006),mid*.55);
            vec3 solarHi=tiMid*mix(vec3(1.0),vec3(1.022,1.012,.992),sun*.68);
            col=mix(solarHi,solarHi/(.88+.24*max(0.0,lum)),sun*.52);
          }else if(castleGrade>.5){
            // Ghibli Gouache Highland LUT: continuous aerial depth veil + sunlit sky light-wrap around iron & players.
            float castleHaze=smoothstep(10.0,68.0,lin)*.058;
            vec3 cHazeTone=mix(vec3(.56,.64,.66),vec3(.82,.69,.52),meadowGold);
            col=mix(col,cHazeTone,castleHaze);
            float wrapMask=clamp(luma(blur)-lum,0.0,1.0)*smoothstep(1.2,22.0,lin);
            col+=blur*mix(vec3(.13,.16,.19),vec3(.24,.17,.10),meadowGold)*wrapMask;
            vec3 cShadow=col+mix(vec3(-.003,.005,.012),vec3(.007,.003,-.002),meadowGold)*shade;
            vec3 cMid=cShadow*mix(vec3(1.0),mix(vec3(1.005,1.002,.986),vec3(1.036,1.004,.942),meadowGold),mid*.52);
            vec3 cHi=cMid*mix(vec3(1.0),mix(vec3(1.024,1.008,.972),vec3(1.066,1.008,.912),meadowGold),sun*.72);
            col=mix(cHi,cHi/(.92+.15*max(0.0,lum)),sun*.36);
          }else{
            // NBA 2K Next-Gen Showtime Arena Broadcast LUT + Upper-Bowl Spotlight Haze & Hardwood Light-Wrap.
            float arenaHaze=smoothstep(19.0,57.0,lin)*.045;
            col=mix(col,vec3(.19,.15,.27),arenaHaze);
            // Optical arena spotlight wrap around foreground player shoulders, ball & stanchion (never washing out court floor).
            float wrapMask=clamp(luma(blur)-lum,0.0,1.0)*smoothstep(1.2,16.5,lin)*(1.0-smoothstep(.42,.68,lum));
            col+=blur*vec3(.21,.17,.11)*wrapMask;
            // Royal-purple theatrical shadow depth + warm blonde-maple & broadcast skin midtones + anti-glare highlight roll-off.
            vec3 bowlShadow=col+vec3(-.002,-.004,.004)*shade;
            vec3 showMid=bowlShadow*mix(vec3(1.0),vec3(1.016,1.002,.982),mid*.54);
            vec3 goldHi=showMid*mix(vec3(1.0),vec3(1.020,1.005,.972),sun*.58);
            col=mix(goldHi,goldHi/(.93+.13*max(0.0,lum)),sun*.32);
          }
          // Warm / Apollo Anamorphic Sun Lens Glare when camera looks toward the sun.
          if(sunScreen.z>0.01&&arenaGrade<.5){
            vec2 sunDelta=(vUv-sunScreen.xy)*vec2(aspect,1.0);
            float radialGlow=exp(-dot(sunDelta,sunDelta)*2.2);
            float anamorphicStreak=exp(-abs(sunDelta.y)*14.0)*exp(-abs(sunDelta.x)*1.6);
            vec3 glareCol=forestGrade>.5?vec3(1.0,.82,.46):
              (lunarGrade>.5?vec3(.78,.89,1.0):mix(vec3(.95,.92,.82),vec3(1.0,.74,.38),meadowGold));
            col+=glareCol*(radialGlow*.050+anamorphicStreak*(lunarGrade>.5?.073:.055))*sunScreen.z;
          }
          // Subtle 35mm monochrome micro-grain removes sterile digital CG cleanliness.
          float gHash=fract(sin(dot(gl_FragCoord.xy+vec2(gradeTime*43.1,gradeTime*19.7),vec2(12.9898,78.233)))*43758.5453);
          float grainAmp=arenaGrade>.5?.010:.014;
          col+=(gHash-.5)*grainAmp*(.45+.55*mid);
        }

        #ifdef DESKTOP_FILM
        // Shape the display-space midtones, then roll off the brightest channel
        // with one gain for RGB to preserve the color of jerseys and rim lights.
        float displayLum=clamp(luma(col),0.0,1.0);
        col*=1.0+.24*(displayLum-.35)*(1.0-displayLum);
        float peak=max(col.r,max(col.g,col.b));
        float shoulder=max(peak-.78,0.0);
        col*=1.0-(shoulder-shoulder/(1.0+2.5*shoulder))/max(.0001,peak);
        #endif
        vec2 d=(vUv-0.5)*vec2(aspect,1.0);
        col*=1.0-vigStrength*smoothstep(vigInner,vigOuter,length(d)/0.72);
        if(pg>0.01){
          // Suffocating grey-purple haze across the entire frame + CRT snow & pulsing dark-violet vignette
          col=mix(col,vec3(0.24,0.19,0.29),pg*0.24);
          col+=vec3(0.55,0.42,0.72)*pgSnow*0.28;
          float pVig=smoothstep(0.32,0.96,length(d)/0.72);
          col=mix(col,vec3(0.08,0.04,0.13),pVig*pg*(0.42+0.18*sin(gradeTime*2.6)));
        }

        gl_FragColor=vec4(clamp(col,0.0,1.0),1.0);
      }`,
    depthTest:false,depthWrite:false
  });

  let rtScene=null,rtA=null,rtB=null,rtAir=null,rtFocus=null,rtFoliage=null,rtW=0,rtH=0;
  let focusActive=false;
  const focusDirection=new THREE.Vector3(),focusOffset=new THREE.Vector3();
  const focus={near:0,far:0,strength:0,foreground:false};
  const foregroundRange=new THREE.Vector2();
  const size=new THREE.Vector2();

  // The main render target always has a Z-buffer, independently of whether we read its depth texture.
  function makeRT(w,h,opts){
    const wantDepthTex=!!(opts&&opts.depthTexture);
    const rt=new THREE.WebGLRenderTarget(w,h,{
      minFilter:THREE.LinearFilter,magFilter:THREE.LinearFilter,
      format:THREE.RGBAFormat,type:THREE.UnsignedByteType,
      depthBuffer:!!(opts&&opts.depthBuffer),stencilBuffer:false
    });
    /* 关键:sRGB 编码的 RT,场景写进来的像素和写进画布时一模一样 */
    // Store display-space bytes for the existing grade. Leave the texture untagged so later passes sample the bytes as written.
    if(wantDepthTex || opts?.depthBuffer) rt.aibaDisplayColorSpace=THREE.SRGBColorSpace;
    if(wantDepthTex&&hasDepth){
      rt.depthTexture=new THREE.DepthTexture(w,h);
      rt.depthTexture.type=THREE.UnsignedShortType;
    }
    return rt;
  }
  function disposeRT(rt){
    if(!rt)return;
    if(rt.depthTexture&&rt.depthTexture.dispose)rt.depthTexture.dispose();
    rt.dispose();
  }
  function ensureTargets(){
    renderer.getDrawingBufferSize(size);
    const w=Math.max(2,size.x|0),h=Math.max(2,size.y|0);
    if(w===rtW&&h===rtH&&rtScene)return;
    disposeRT(rtScene);disposeRT(rtA);disposeRT(rtB);disposeRT(rtAir);disposeRT(rtFocus);disposeRT(rtFoliage);
    rtAir=rtFocus=rtFoliage=null;
    rtW=w;rtH=h;
    rtScene=makeRT(w,h,{depthBuffer:true,depthTexture:hasDepth});
    if(!FULL){rtA=rtB=null;return;}
    /* 模糊链跑在 1/8 分辨率上:泛光和柔化都不需要细节,却省掉 63/64 的填充率。
       这两张只画全屏四边形,不需要任何深度。 */
    const bw=Math.max(2,w>>BLUR_SHIFT),bh=Math.max(2,h>>BLUR_SHIFT);
    rtA=makeRT(bw,bh,{depthBuffer:false,depthTexture:false});
    rtB=makeRT(bw,bh,{depthBuffer:false,depthTexture:false});
  }

  function drawPass(mat,target){
    quad.material=mat;
    renderer.setRenderTarget(target||null);
    baseRender(fsScene,fsCam);
  }

  function drawVenueAir(weather){
    if(!rtAir){
      // Half-res air pass on desktop (1/4 on coarse mobile) keeps distant tree silhouettes crisp and free of blocky halos.
      const shift=COARSE?2:1;
      rtAir=makeRT(Math.max(2,rtW>>shift),Math.max(2,rtH>>shift),{depthBuffer:false});
      rtAir.texture.colorSpace=THREE.NoColorSpace;
    }
    const mat=weather.airMaterial,u=mat.uniforms;
    u.sceneDepth.value=rtScene.depthTexture;
    u.invProjection.value.copy(camera.projectionMatrixInverse);
    u.cameraWorld.value.copy(camera.matrixWorld);
    if(u.airViewProjection){
      u.airViewProjection.value.multiplyMatrices(camera.projectionMatrix,camera.matrixWorldInverse);
      u.cameraClip.value.set(camera.near,camera.far);
      u.airAspect.value=camera.aspect;
    }
    drawPass(mat,rtAir);
    u.sceneDepth.value=null;
    return rtAir.texture;
  }

  function lowMeadowFocus(weather){
    if(!weather?.court||camera.userData.firstPerson||camera.position.y>2.25)return 0;
    if(camera.userData.meadowTele&&!camera.userData.meadowTeleIntro)return 0;
    const height=camera.position.y-weather.court.heightAt(camera.position.x,camera.position.z);
    if(height<.08||height>=1.36)return 0;
    camera.getWorldDirection(focusDirection);
    if(Math.abs(focusDirection.y)>.48)return 0;
    const hoop=focusOffset.copy(HOOP).sub(camera.position).dot(focusDirection);
    if(hoop<1.2)return 0;
    focusOffset.copy(player.g.position);
    focusOffset.y+=1.05;
    const playerDepth=player.g.visible?focusOffset.sub(camera.position).dot(focusDirection):0;
    const protectedDepth=playerDepth>.35?Math.min(hoop,playerDepth):hoop;
    const maxEnd=camera.userData.meadowTeleIntro?4.3:3.65;
    const end=Math.min(maxEnd,protectedDepth-.63);
    if(end<.66)return 0;
    foregroundRange.set(Math.min(1.04,end*.43),end);
    const topH=camera.userData.meadowTeleIntro?1.36:1.24;
    return (camera.userData.meadowTeleIntro?.76:.93)*(1-THREE.MathUtils.smoothstep(height,.55,topH));
  }

  function drawFoliageDepth(forest){
    if(!rtFoliage)rtFoliage=makeRT(Math.max(2,rtW>>1),Math.max(2,rtH>>1),{depthBuffer:true,depthTexture:true});
    const mask=camera.layers.mask,background=scene.background,shadows=renderer.shadowMap.autoUpdate;
    try{
      camera.layers.set(forest.foregroundLayer);
      scene.background=null;
      renderer.shadowMap.autoUpdate=false;
      renderer.setRenderTarget(rtFoliage);
      renderer.clear(false,true,false);
      baseRender(scene,camera);
    }finally{
      camera.layers.mask=mask;
      scene.background=background;
      renderer.shadowMap.autoUpdate=shadows;
    }
    return rtFoliage.depthTexture;
  }

  function drawFocus(weather,foreground,forest,foliage){
    if(!rtFocus){
      const fShift=COARSE?2:1;
      rtFocus=makeRT(Math.max(2,rtW>>fShift),Math.max(2,rtH>>fShift),{depthBuffer:false});
      rtFocus.texture.colorSpace=THREE.NoColorSpace;
    }
    const meadow=weather&&!lookLocked;
    const preset=(typeof currentScenePreset==="string"&&currentScenePreset)||document.documentElement.dataset.scenePreset||"indoor";
    const lunar=preset==="lunarCrater"&&!lookLocked;
    const isFP=camera.userData.firstPerson===true;
    const heroFocus=camera.userData.heroFocus;
    focus.foreground=!heroFocus&&(!isFP||!!forest)&&foreground>.001;
    if(heroFocus){
      camera.getWorldDirection(focusDirection);
      let furthest=0;
      for(const point of heroFocus.points){
        furthest=Math.max(furthest,focusOffset.copy(point).sub(camera.position).dot(focusDirection));
      }
      focus.near=Math.max(.6,furthest+heroFocus.padding);
      focus.far=focus.near+heroFocus.falloff;
      focus.strength=heroFocus.strength*(COARSE?.82:1);
    }else if(focus.foreground){
      focus.near=forest ? .34 : foregroundRange.x;
      focus.far=forest ? 4.15 : foregroundRange.y;
      focus.strength=foreground*(COARSE?.87:1);
    }else{
      camera.getWorldDirection(focusDirection);
      const rimDepth=focusOffset.copy(HOOP).sub(camera.position).dot(focusDirection);
      const rimDist=camera.position.distanceTo(HOOP);
      if(isFP){
        // In First-Person, keep the entire court, hoop, backboard & courtside spectators (< rimDepth+5.2m) tack-sharp,
        // then smoothly defocus the distant hills, forest belts & mountain backdrop behind them.
        focus.near=Math.max(13.5,rimDist+4.5,Math.max(0,rimDepth)+5.2);
        focus.far=focus.near+(meadow?24:lunar?28:18);
        focus.strength=(meadow?.86:lunar?.58:.76)*(COARSE?.85:1);
      }else{
        focus.near=Math.max(P.dofNear,Math.max(0,rimDepth)+11,meadow?22:16);
        focus.far=Math.max(P.dofFar,focus.near+(meadow?48:38));
        focus.strength=(meadow?.48:P.dof)*(COARSE?.83:1);
      }
    }
    const u=focusMat.uniforms,pixels=heroFocus?.pixels??(focus.foreground?(forest?39:34):isFP?19.5:(meadow?12.5:9.5));
    u.foreground.value=focus.foreground?(forest?2:1):0;
    const scale=rtH/Math.max(1,renderer.domElement.clientHeight);
    u.tScene.value=rtScene.texture;u.tDepth.value=rtScene.depthTexture;
    u.tFoliage.value=foliage;
    u.camNear.value=camera.near;u.camFar.value=camera.far;
    u.clearRange.value.set(focus.near,focus.far);
    u.radius.value.set(pixels*scale/rtW,pixels*scale/rtH);
    drawPass(focusMat,rtFocus);
    return rtFocus.texture;
  }

  function drawContactOcclusion(){
    gtaoForFrame=false;
    if(!aoEnabled||gtaoFailed||!rtScene.depthTexture)return null;
    try{
      const w=Math.max(2,rtW>>1),h=Math.max(2,rtH>>1);
      if(!gtao){
        gtao=new THREE.GTAOPass(scene,camera,w,h,{depthTexture:rtScene.depthTexture},
          {radius:.36,thickness:.22,scale:1.25,samples:16},{radius:3,samples:12});
        gtao.output=THREE.GTAOPass.OUTPUT.Off;
        gtaoDepth=rtScene.depthTexture;
      }
      if(gtaoDepth!==rtScene.depthTexture){
        gtaoDepth=rtScene.depthTexture;
        gtao.setGBuffer(gtaoDepth);
      }
      if(gtao.width!==w||gtao.height!==h)gtao.setSize(w,h);
      // Reconstruct normals from the existing scene depth. No second geometry pass.
      gtao.render(renderer,null,null);
    }
    catch(error){
      gtaoFailed=true;
      gtao?.dispose();gtao=gtaoDepth=null;
      console.warn("[AIBAGrade] contact occlusion disabled:",error);
      return null;
    }
    gtaoForFrame=true;
    return gtao.gtaoMap;
  }

  function composite(air,lens,forest,foliage,weather,ao){
    const u=compMat.uniforms;
    const preset=(typeof currentScenePreset==="string"&&currentScenePreset)||document.documentElement.dataset.scenePreset||"indoor";
    u.tVenueAir.value=air;u.useVenueAir.value=air?1:0;
    const modern=modernLook[preset];
    u.tAO.value=ao;u.aoStrength.value=ao?(modern?.ao??.30):0;
    u.forestGrade.value=forest&&!lookLocked?1:0;
    u.phantomGlitch.value=(forest&&forest.phantom&&forest.phantom.active)?(forest.phantom.glitch||0):0;
    u.meadowGrade.value=weather&&!lookLocked?1:0;
    u.lunarGrade.value=preset==="lunarCrater"&&!lookLocked?1:0;
    u.castleVenue.value=preset==="walkingCastle"?1:0;
    u.castleGrade.value=FULL&&u.castleVenue.value&&!lookLocked?1:0;
    u.arenaGrade.value=(preset==="indoor"||preset==="theater90s")&&!lookLocked?1:0;
    u.hasSceneDepth.value=rtScene&&rtScene.depthTexture?1:0;
    u.meadowGold.value=weather?weather.uniforms.meadowSky.value.y:(RT_SVC.environmentRoot.userData.placeState?.castle?.skyGold||0);
    u.gradeTime.value=(performance.now()%100000)*.001;
    u.tFoliage.value=foliage;
    u.texelSize.value.set(1/Math.max(2,rtW),1/Math.max(2,rtH));
    if(typeof sun!=="undefined"&&sun){
      focusOffset.copy(sun.position).normalize();
      camera.getWorldDirection(focusDirection);
      const facing=THREE.MathUtils.clamp((focusDirection.dot(focusOffset)+.15)/.85,0,1);
      focusOffset.multiplyScalar(120).add(camera.position).project(camera);
      u.sunScreen.value.set(focusOffset.x*.5+.5,focusOffset.y*.5+.5,facing);
    }else u.sunScreen.value.set(.5,.2,0);
    // In rainforest, volumetric Tyndall shafts fill the court; in flowerCourt, valley mist starts behind the court (18..36m) so spectators stay crisp.
    // Under telephoto compression, shift valley mist slightly deeper so the court, hoop & colossal golden snow peak stay crisp.
    const teleMeadow=!!(weather&&camera.userData.meadowTele);
    const isCastleAir=preset==="walkingCastle";
    u.airStart.value=forest?3:(isCastleAir?20:(teleMeadow?30:18));u.airEnd.value=forest?21:(isCastleAir?82:(teleMeadow?74:36));
    u.tScene.value=rtScene.texture;u.tBlur.value=(rtB||rtScene).texture;
    u.tDepth.value=rtScene.depthTexture||null;
    u.tFocus.value=lens;u.useDepth.value=lens?1:0;
    u.camNear.value=camera.near;u.camFar.value=camera.far;
    u.exposure.value=FULL?P.exposure:1;u.contrast.value=FULL?P.contrast:1;
    u.saturation.value=FULL?P.saturation:1;u.lift.value=FULL?P.lift:0;
    u.warm.value.set(FULL?P.warmR:1,FULL?P.warmG:1,FULL?P.warmB:1);
    u.bloomThreshold.value=FULL?P.bloomThreshold:1;u.bloomStrength.value=FULL?P.bloomStrength:0;
    u.highlightsOnly.value=FULL&&P.highlightsOnly?1:0;
    u.shadowKeep.value=P.shadowKeep;u.toeEnd.value=P.toeEnd;
    u.vigStrength.value=FULL?P.vignette:0;u.vigInner.value=P.vignetteInner;u.vigOuter.value=P.vignetteOuter;
    u.aspect.value=rtW/Math.max(1,rtH);
    u.dofStrength.value=lens?focus.strength:0;u.dofNear.value=focus.near;u.dofFar.value=focus.far;
    u.dofForeground.value=focus.foreground?1:0;
    u.dofNearCoverage.value=lens&&focus.foreground&&forest?1:0;
    const cineState=(typeof G!=="undefined"&&G&&/^(pregame|replay|victorycine|wincine|lastshot)$/.test(G.state))||!!camera.userData.heroFocus;
    u.cinematicBokeh.value=FULL&&cineState?1:0;
    drawPass(compMat,null);
  }

  const baseRender=renderer.render.bind(renderer);
  let failed=false;
  renderer.render=function(sc,cam){
    /* 只接管主场景。装备预览等自带 scene/camera 的离屏渲染原样放行。 */
    if(sc!==scene||cam!==camera)return baseRender(sc,cam);
    const place=RT_SVC.environmentRoot.userData.placeState;
    const weather=place?.meadow,forest=place?.rainforest,castleAir=place?.castleAir,atmosphere=forest||weather||castleAir;
    const foreground=hasDepth&&P.dof>.001?(forest?.94:lowMeadowFocus(weather)):0;
    const farLens=camera.userData.firstPerson===true;
    const wantsFocus=hasDepth&&P.dof>.001&&(farLens||foreground>.001||!!camera.userData.heroFocus);
    const studyAir=castleAir?.solstice&&hasDepth;
    focusActive=false;
    if(failed||!P.enabled||(!FULL&&!wantsFocus&&!(forest&&hasDepth)&&!studyAir)){
      gtaoForFrame=false;
      if(atmosphere)atmosphere.fallback.visible=!atmosphere.fxDisabled;
      if(rtAir){disposeRT(rtAir);rtAir=null;}
      if(rtFoliage){disposeRT(rtFoliage);rtFoliage=null;}
      return baseRender(sc,cam);
    }
    try{
      ensureTargets();
      const useAir=!!(atmosphere&&!atmosphere.fxDisabled&&rtScene.depthTexture&&(forest||studyAir||(!COARSE&&!WEAK)));
      if(atmosphere)atmosphere.fallback.visible=!useAir&&!atmosphere.fxDisabled;
      if(!useAir&&rtAir){disposeRT(rtAir);rtAir=null;}
      renderer.setRenderTarget(rtScene);
      baseRender(sc,cam);

      if(FULL){
        const blur=blurMat.uniforms,bw=Math.max(2,rtW>>BLUR_SHIFT),bh=Math.max(2,rtH>>BLUR_SHIFT);
        const stage=window.AIBAShow?.rimLight?.strength||0;
        blur.highlightCut.value=P.highlightsOnly?Math.max(.05,P.bloomThreshold-.045*stage):0;
        blur.tDiffuse.value=rtScene.texture;
        blur.dir.value.set(P.blurSpread/bw,0);drawPass(blurMat,rtA);
        blur.highlightCut.value=0;
        blur.tDiffuse.value=rtA.texture;
        blur.dir.value.set(0,P.blurSpread/bh);drawPass(blurMat,rtB);
      }

      const air=useAir?drawVenueAir(atmosphere):null;
      const foliage=forest&&wantsFocus&&!camera.userData.heroFocus?drawFoliageDepth(forest):null;
      if(!foliage&&rtFoliage){disposeRT(rtFoliage);rtFoliage=null;}
      const lens=wantsFocus&&rtScene.depthTexture?drawFocus(weather,foreground,forest,foliage):null;
      focusActive=!!lens;
      composite(air,lens,forest,foliage,weather,drawContactOcclusion());
      renderer.setRenderTarget(null);
    }catch(e){
      /* 后期挂了不能连累游戏:退回直出,并且不再重试。 */
      failed=true;focusActive=false;gtaoForFrame=false;
      if(atmosphere)atmosphere.fallback.visible=true;
      try{renderer.setRenderTarget(null);}catch(e2){}
      if(window.console&&console.warn)console.warn("[AIBAGrade] post pass disabled:",e);
      baseRender(sc,cam);
    }
  };

  /* 场景切换时换配方。applyScenePreset 是 environments.js 的顶层函数声明,
     所以挂在 window 上,可以在这里包一层;它自己不知道有后期这一层的存在。 */
  if(typeof window.applyScenePreset==="function"){
    const origPreset=window.applyScenePreset;
    window.applyScenePreset=function(){
      const r=origPreset.apply(this,arguments);
      applyLook();
      return r;
    };
  }
  applyLook();

  const API={
    params:P,LOOKS,
    /* AIBAGrade.set({contrast:1.2,vignette:.5}) —— 立即生效,方便对着画面调。
       调过之后场景切换不再覆盖(否则换个场景就把你手调的值冲掉了);
       AIBAGrade.unlock() 交还给场景配方。 */
    set(patch){lookLocked=true;Object.assign(P,patch||{});return Object.assign({},P);},
    unlock(){lookLocked=false;applyLook();return Object.assign({},P);},
    get(){return Object.assign({},P);},
    setEnabled(on){P.enabled=!!on;},
    isActive(){return P.enabled&&!failed&&(FULL||focusActive);},
    focusInfo(){return focusActive?{...focus,vegetationOnly:!!rtFoliage}:null;},
    hasDepth,coarse:COARSE,weak:WEAK,mode:FX_MODE,
    contactOcclusionActive(){return gtaoForFrame;},
    /* 给回归测试用:场景 RT 到底有没有 Z-buffer。
       没有的话整场就没有遮挡判定 —— 这条只在 pointer:coarse 的 lite 档翻过车,
       桌面走 full 档永远是 true,所以断言必须在**手机上下文**里跑才有意义。 */
    rtInfo(){return rtScene?{
      w:rtW,h:rtH,
      depthBuffer:!!rtScene.depthBuffer,
      depthTexture:!!rtScene.depthTexture
    }:null;}
  };
  window.AIBAGrade=API;
  window.AIBA.runtime.register("rendering:grade",Object.freeze(API));
})();
