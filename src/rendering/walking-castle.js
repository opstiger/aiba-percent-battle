/* Castle geometry stays in court space. The scenery advances past it at the speed of its planted feet. */
(function(global){
  "use strict";

  const lowerDeck=-34,groundY=lowerDeck-41.2,section=320,stepTime=3.58,stance=.74,stride=5.1;
  const roofBounds=Object.freeze({half:9.62,low:-12.35,high:21.73});
  const travelSpeed=stride/(stepTime*stance),cradleY=lowerDeck-25;
  const cradleScale={x:.78,y:.96,z:.80},cradleOffset={x:.65,z:1.25};
  const tau=2*Math.PI;
  const iron=0x28383d,soot=0x392e32,copper=0xb56244,brass=0xd9ab60,patina=0x4c8281;
  const wood=0x694738,plaster=0xe2bb83,gold=0xffce76,cream=0xf3deaa;
  const axisY=new THREE.Vector3(0,1,0);
  const wrap=(v,m)=>((v%m)+m)%m;
  const smooth=THREE.MathUtils.smoothstep;

  function mesh(parent,geo,mat,name){
    const object=new THREE.Mesh(geo,mat);object.name=name;parent.add(object);return object;
  }
  function pastureNoise(x,z,period,seed){
    const ix=Math.floor(x),iz=Math.floor(z);
    const fx=smooth(x-ix,0,1),fz=smooth(z-iz,0,1);
    const grain=(a,b)=>{
      let n=Math.imul(a+seed,374761393)^Math.imul(wrap(b,period)+seed,668265263);
      n=Math.imul(n^(n>>>13),1274126177);
      return ((n^(n>>>16))>>>0)/4294967296;
    };
    const lerp=THREE.MathUtils.lerp;
    return lerp(lerp(grain(ix,iz),grain(ix+1,iz),fx),lerp(grain(ix,iz+1),grain(ix+1,iz+1),fx),fz);
  }
  function heightAt(x,z){
    const f=z/section,bank=smooth(Math.abs(x),19.5,49);
    const ridge=pastureNoise(x/67,f*4,4,37);
    const hill=pastureNoise(x/28,f*10,10,82);
    const hummocks=pastureNoise(x/11,f*24,24,133);
    return groundY+bank*(ridge*17+hill*6+hummocks*2.25-11);
  }
  function linear(hex){return new THREE.Color(hex).convertSRGBToLinear();}

  // Shared Ghibli-style macro pasture fields: seamless world-space drifting cloud shadows (8 slots),
  // colossal sky-bird shadow sweep, and sweeping sunlit wind-wave bands synchronized across terrain, grass & foliage.
  const pastureAtmosphereGLSL=`
    uniform vec4 passingCloud[8];
    uniform vec4 giantBirdShadow;
    float pHash(vec2 p){
      p=fract(p*vec2(123.34,456.21));
      p+=dot(p,p+45.32);
      return fract(p.x*p.y);
    }
    float pNoise(vec2 p){
      vec2 i=floor(p),f=fract(p);
      f=f*f*(3.0-2.0*f);
      return mix(
        mix(pHash(i),pHash(i+vec2(1.0,0.0)),f.x),
        mix(pHash(i+vec2(0.0,1.0)),pHash(i+vec2(1.0,1.0)),f.x),
        f.y
      );
    }
    float pFbm(vec2 p){
      float v=0.0,a=0.5;
      mat2 rot=mat2(0.8,-0.6,0.6,0.8);
      for(int i=0;i<3;i++){
        v+=a*pNoise(p);
        p=rot*p*2.03+vec2(17.1,9.3);
        a*=0.5;
      }
      return v;
    }
    // World-space drifting cumulus cloud shadow (0 = full sun, 1 = cool Ghibli cloud shade) + giant bird eclipse.
    float sampleCloudShadow(vec2 groundXZ,float clock){
      vec2 drift=-vec2(1.59,.42)*clock;
      vec2 uv=(groundXZ+drift+vec2(-17.,26.))*.012;
      float n=pFbm(uv+vec2(0.35*sin(uv.y*1.9),0.35*cos(uv.x*1.7)));
      float coverage=.36*smoothstep(.28,.58,n);
      for(int i=0;i<8;i++){
        vec4 cloud=passingCloud[i];
        vec2 d=(groundXZ-cloud.xy)/max(vec2(1.0),cloud.zw);
        float edge=length(d)+.44*(n-.45);
        coverage=max(coverage,(1.-smoothstep(.30,1.12,edge))*(.56+.42*n));
      }
      if(giantBirdShadow.w>0.01){
        vec2 bd=(groundXZ-giantBirdShadow.xy)/max(1.0,giantBirdShadow.z);
        // Sculpted sweeping bird-wing silhouette (wide span X, tapered body/tail Z).
        float body=length(bd*vec2(2.6,1.1));
        float wings=length(vec2(bd.x*0.72,bd.y*2.15+abs(bd.x)*0.42));
        float birdMask=max(1.0-smoothstep(0.32,1.05,body),1.0-smoothstep(0.38,1.12,wings));
        coverage=max(coverage,birdMask*giantBirdShadow.w);
      }
      return coverage;
    }
    // Macro sweeping wind-wave crest (0..1) aligned with MEADOW_WIND_DIR (0.8819, 0.4714).
    float sampleWindWave(vec2 groundXZ,float clock){
      vec2 wDir=vec2(0.8819,0.4714);
      vec2 wPerp=vec2(-0.4714,0.8819);
      float along=dot(groundXZ,wDir);
      float across=dot(groundXZ,wPerp);
      float warp=pNoise(groundXZ*0.015+vec2(clock*0.09,-clock*0.05))*4.2;
      float waveA=0.5+0.5*sin(along*0.058-clock*1.45+warp);
      float waveB=0.5+0.5*sin(along*0.098+across*0.024-clock*2.05+warp*0.6);
      float gustMask=smoothstep(0.28,0.82,pNoise(groundXZ*0.0085-wDir*clock*0.18));
      return pow(waveA*0.62+waveB*0.38,2.1)*(0.35+0.65*gustMask);
    }
    // Castle body + heavy claw contact shadow + compressed earth footprint ring.
    vec2 sampleCastleGround(vec2 worldXZ,vec4 contacts[4]){
      // High tiers project farther down-sun and have wider penumbrae.
      vec2 ray=vec2(58.,-19.)/37.;
      float belly=length((worldXZ-vec2(1.,3.)-ray*20.)/vec2(21.,23.));
      float tower=length((worldXZ-vec2(-2.,2.)-ray*46.)/vec2(27.,26.));
      float crown=length((worldXZ-vec2(1.,6.)-ray*66.)/vec2(16.,22.));
      float cover=max((1.-smoothstep(.57,1.40,belly))*.42,
                  max((1.-smoothstep(.36,1.56,tower))*.37,(1.-smoothstep(.20,1.72,crown))*.24));
      float roots=0.0,trample=0.0;
      for(int i=0;i<4;i++){
        vec4 foot=contacts[i];
        vec2 delta=(worldXZ-foot.xy)/max(0.2,foot.z);
        float d2=dot(delta,delta*vec2(1.0,0.49));
        roots=max(roots,(1.0-smoothstep(0.14,0.95,d2))*foot.w*1.38);
        trample=max(trample,(1.0-smoothstep(0.08,0.58,d2))*foot.w);
      }
      return vec2(min(0.76,cover+roots),clamp(trample,0.0,1.0));
    }
    float sampleCastleShadow(vec2 worldXZ,vec4 contacts[4]){
      return sampleCastleGround(worldXZ,contacts).x;
    }
  `;

  function grassClumps(s,shared){
    const positions=[];
    // Broader, graceful curved ribbon blades (Miyazaki/BotW style) to avoid sub-pixel aliasing at 50-100m.
    for(const [i,[x,z,h,bend,width]] of [[-.26,-.16,.78,.36,.125],[.18,.18,.98,.42,.105],
      [.07,-.26,.72,.30,.118],[-.22,.19,1.22,.46,.112],[.31,-.07,.86,.48,.120],
      [-.04,.09,.94,.38,.102],[.29,.27,.74,.38,.110]].entries()){
      const angle=i*2.39,ax=Math.cos(angle),az=Math.sin(angle);
      const root=v(x,0,z),mid=v(x+az*bend*.38,h*.54,z-ax*bend*.38),tip=v(x+az*bend,h,z-ax*bend);
      const left=(point,w)=>point.clone().add(v(-ax*w*.5,0,-az*w*.5));
      const right=(point,w)=>point.clone().add(v(ax*w*.5,0,az*w*.5));
      for(const p of [left(root,width),right(root,width),left(mid,width*.72),
        right(root,width),right(mid,width*.72),left(mid,width*.72),
        left(mid,width*.72),right(mid,width*.72),tip])
        positions.push(p.x,p.y,p.z);
    }
    const geo=new THREE.BufferGeometry();geo.setAttribute("position",new THREE.Float32BufferAttribute(positions,3));
    geo.setAttribute("normal",new THREE.Float32BufferAttribute(positions.map((_,i)=>i%3===1?1:0),3));
    const mat=new THREE.MeshLambertMaterial({side:THREE.DoubleSide});
    mat.onBeforeCompile=shader=>{
      shader.uniforms.passingCloud={value:s.passingCloud};
      shader.uniforms.giantBirdShadow=shared.giantBirdShadow;
      shader.uniforms.seasonTint=shared.seasonTint;
      shader.uniforms.snowCover=shared.snowCover;
      shader.uniforms.pastureClock=shared.clock;
      shader.uniforms.pastureTravel=shared.travel;
      shader.uniforms.sunDirection={value:sun.position};
      shader.uniforms.clawContact={value:shared.contacts};
      shader.vertexShader=`uniform float pastureClock;varying float bladeTip;varying vec3 grassWorld;\n${AIBAMeadowWeather.windGLSL}\n`+
        shader.vertexShader.replace("#include <begin_vertex>",`
          #include <begin_vertex>
          bladeTip=clamp(position.y/1.15,0.,1.);
          vec2 anchor=(modelMatrix*instanceMatrix[3]).xz;
          vec3 gust=sampleMeadowWind(anchor,pastureClock,.72);
          vec2 wind=MEADOW_WIND_DIR*gust.x+MEADOW_WIND_PERP*gust.y;
          transformed.xz+=meadowLocalWind(instanceMatrix,wind)*bladeTip*bladeTip*1.35;
          grassWorld=(modelMatrix*instanceMatrix*vec4(transformed,1.0)).xyz;`)
        .replace("#include <lights_lambert_vertex>",`
          #include <lights_lambert_vertex>
          #ifdef DOUBLE_SIDED
            vLightBack=mix(vLightBack,vLightFront,.86);
            vIndirectBack=vIndirectFront;
          #endif`);
      shader.fragmentShader=`uniform float pastureClock,pastureTravel,snowCover;uniform vec3 sunDirection,seasonTint;uniform vec4 clawContact[4];
        varying float bladeTip;varying vec3 grassWorld;\n${pastureAtmosphereGLSL}\n`+
        shader.fragmentShader.replace("#include <color_fragment>",`
          #include <color_fragment>
          vec2 groundXZ=vec2(grassWorld.x,grassWorld.z-pastureTravel);
          float cloudSh=sampleCloudShadow(groundXZ,pastureClock);
          float wWave=sampleWindWave(groundXZ,pastureClock);
          float cShade=sampleCastleShadow(grassWorld.xz,clawContact);
          // Seamless root-to-tip gradient matched to painted turf so clumps emerge organically without dark speckles.
          vec3 tipGrad=mix(vec3(0.78,0.86,0.74),vec3(1.18,1.15,0.82),smoothstep(0.0,1.0,bladeTip));
          diffuseColor.rgb*=tipGrad*seasonTint;
          diffuseColor.rgb=mix(diffuseColor.rgb,vec3(0.76,0.81,0.86),snowCover*smoothstep(0.18,0.85,bladeTip)*0.72);
          // Synchronized wind-wave sunlight ripple across bent grass tips.
          diffuseColor.rgb=mix(diffuseColor.rgb,diffuseColor.rgb*vec3(1.14,1.11,0.89),wWave*bladeTip*0.40*(1.0-cloudSh*0.75));
          // Backlit subsurface translucency when looking toward the sun.
          vec3 viewDir=normalize(cameraPosition-grassWorld);
          vec3 sunDir=normalize(sunDirection);
          float backlit=pow(max(0.0,dot(viewDir,-sunDir)),2.6)*bladeTip*(1.0-cloudSh*0.8);
          diffuseColor.rgb+=vec3(0.09,0.10,0.037)*backlit;
          // Synchronized cool cerulean-teal cloud shadow & castle shadow (eliminates bright speckles in shade).
          diffuseColor.rgb*=mix(vec3(1.0),vec3(0.58,0.72,0.78),cloudSh*0.78);
          diffuseColor.rgb*=1.0-cShade*(1.-cloudSh*.56);
        `).replace("#include <fog_fragment>",`
          #ifdef USE_FOG
            float gFog=smoothstep(14.,465.,vFogDepth);
            gl_FragColor.rgb=mix(gl_FragColor.rgb,fogColor,gFog*.92);
          #endif
        `);
    };
    mat.customProgramCacheKey=()=>"castleGhibliGrassV4";
    const count=s.mobile?1750:4800,r=s.r,points=[];
    // Velvety Kazuo Oga gouache alpine greens matched to the painted turf below.
    const colors=[0x5b744c,0x65764c,0x78834f,0x506b4a,0x718055,0x828b59].map(linear);
    for(let i=0;i<count;i++){
      const side=i%2===0?-1:1;
      // Dedicated foot-wrapping grass band (|x|=8..23) nests the giant claws inside tall grass;
      // outer band fills foreground hills & mid-ground slopes for rich cinema depth.
      const nearFoot=i<count*.24;
      const x=nearFoot
        ?side*(7.5+r()*15.5)
        :side*(14+Math.pow(r(),1.55)*(i%4?58:112));
      const z=(r()-.50)*(section-.5);
      const rough=pastureNoise(x/14,z/section*21,21,16),spread=(nearFoot?.95:.88)+r()*1.18;
      points.push({x,z,y:heightAt(x,z)-.10,angle:r()*tau,tone:colors[Math.floor(r()*colors.length)],
        sx:spread*.83,sy:((nearFoot?.52:.40)+r()*.42+rough*.48)*.68,sz:spread*(.66+r()*.32)});
    }
    return {mount(parent){
      const blades=new THREE.InstancedMesh(geo,mat,count),pose=new THREE.Object3D();
      blades.name="castleMeadowGrassClumps";parent.add(blades);
      for(const [i,{x,y,z,angle,tone,sx,sy,sz}] of points.entries()){
        pose.position.set(x,y,z);pose.rotation.y=angle;pose.scale.set(sx,sy,sz);pose.updateMatrix();
        blades.setMatrixAt(i,pose.matrix);blades.setColorAt(i,tone);
      }
      blades.instanceMatrix.needsUpdate=true;blades.instanceColor.needsUpdate=true;
    }};
  }

  function pastureDetails(s,kit,shared){
    const {r,mobile}=s,{b,rod}=builder(kit);
    // Sunlit Ghibli wildflower clusters (cream daisy, buttercup gold, cornflower blue, clover pink).
    const flowers=[0xf0ebd4,0xedd264,0x82b2e0,0xe6b6c2,0xdae398];
    for(const [px,pz] of [[-26,-48],[29,-34],[-38,53],[45,95],[-31,-104],[36,9],[-48,13],[54,-106],[-62,-18],[68,42]]){
      for(let j=0;j<(mobile?22:48);j++){
        const a=r()*tau,d=Math.sqrt(r()),x=px+Math.cos(a)*d*9.6,z=pz+Math.sin(a)*d*9.2;
        const y=heightAt(x,z),h=.24+r()*.42;
        b.box(j%3?0x467b42:0x5d8f44,x,y+h*.45,z,.032,h,.032,.13,0,.18);
        b.add(kit.petal,flowers[wrap(j+Math.round(px),flowers.length)],
          x-h*.087,y+h*.92,z,.12+r()*.14,.058,.12+r()*.14);
      }
    }
    for(let cluster=0;cluster<30;cluster++){
      const side=cluster%2?1:-1,cx=side*(20+Math.pow(r(),1.30)*117),cz=(r()-.5)*300;
      const count=2+Math.floor(r()*6);
      for(let j=0;j<count;j++){
        const x=cx+(r()-.5)*9,z=cz+(r()-.5)*6,y=heightAt(x,z),h=.16+Math.pow(r(),1.8)*1.38;
        b.add("rock",[0x7b7e76,0x8c8f86,0x67726b,0x87877a][j%4],x,y+h*.18,z,h*(1.6+r()),h,h*(.76+r()),.13,r()*tau,.19);
        if(j%2===0)b.add("blob",0x4a7b45,x+h*.14,y+h*.52,z-.12,h*.70,h*.12,h*.52,0,r()*tau,.21);
      }
    }
    // Sloping, wind-shaped groups replace round crowns on featureless poles.
    const crownGeo=new THREE.IcosahedronGeometry(1,s.mobile?0:1);
    const leaf=crownGeo.attributes.position;
    for(let i=0;i<leaf.count;i++){
      const x=leaf.getX(i),y=leaf.getY(i),z=leaf.getZ(i);
      const bump=1+.14*Math.sin(x*6.8+y*3.12+z*6.3);
      leaf.setXYZ(i,x*bump+.16*y,y*bump,z*bump);
    }
    crownGeo.computeVertexNormals();
    // Luminous Ghibli highland tree canopy greens (cool emerald shade to warm sunlit sage).
    const foliage=[0x354f43,0x456347,0x56744e,0x627e55,0x708759,0x426047];
    for(const [side,cx,cz,trees] of [[-1,54,-71,4],[1,63,-109,5],[-1,88,92,8],
        [1,47,55,5],[-1,35,-121,2],[1,122,108,7],[-1,134,-27,7],[1,79,5,3]]){
      for(let j=0;j<trees;j++){
        const x=side*cx+(r()-.5)*19,z=cz+(r()-.5)*22,y=heightAt(x,z),h=2.35+r()*3.95;
        const sway=.13+r()*.15,root=v(x,y-.17,z),knee=v(x-h*.07,y+h*.32,z-.11*h);
        const fork=v(x+h*sway*.44,y+h*.60,z+.028*h);
        rod(root,knee,h*.056,0x544b3d,true);rod(knee,fork,h*.043,0x5f5444,true);
        for(let branch=0;branch<4;branch++){
          const angle=branch*2.4+r()*.7,spread=h*(.18+r()*.20);
          const end=v(fork.x+Math.cos(angle)*spread+h*.13,y+h*(.77+r()*.23),fork.z+Math.sin(angle)*spread);
          rod(knee.clone().lerp(fork,.36+branch*.15),end,h*.018,0x635541,true);
          for(let crown=0;crown<5;crown++){
            const phi=crown*2.4+branch,puff=h*(.16+r()*.17);
            b.add(crownGeo,foliage[(branch+crown+j)%foliage.length],end.x+Math.cos(phi)*h*.14+h*.05,
              end.y+(r()-.5)*h*.14,end.z+Math.sin(phi)*h*.13,
              puff*(1.10+r()*.28),puff*(.88+r()*.37),puff*(.97+r()*.28),.13,r()*tau,-.21);
          }
        }
      }
    }
    crownGeo.dispose();
    const out=b.finish(new THREE.Group(),"castlePastureStoneAndScrub");
    // Sync hillside trees, rocks & wildflowers with the drifting cloud shadows and unified alpine fog.
    out.material.onBeforeCompile=shader=>{
      shader.uniforms.passingCloud={value:s.passingCloud};
      shader.uniforms.giantBirdShadow=shared.giantBirdShadow;
      shader.uniforms.seasonTint=shared.seasonTint;
      shader.uniforms.snowCover=shared.snowCover;
      shader.uniforms.pastureClock=shared.clock;
      shader.uniforms.pastureTravel=shared.travel;
      shader.vertexShader=`varying vec2 detailWorldXZ;varying float detailWorldY;\n`+shader.vertexShader.replace("#include <begin_vertex>",`
        #include <begin_vertex>
        vec4 dWp=modelMatrix*vec4(transformed,1.0);
        detailWorldXZ=dWp.xz;detailWorldY=dWp.y;`);
      shader.fragmentShader=`uniform float pastureClock,pastureTravel,snowCover;uniform vec3 seasonTint;varying vec2 detailWorldXZ;varying float detailWorldY;\n${pastureAtmosphereGLSL}\n`+
        shader.fragmentShader.replace("#include <color_fragment>",`
          #include <color_fragment>
          float cSh=sampleCloudShadow(vec2(detailWorldXZ.x,detailWorldXZ.y-pastureTravel),pastureClock);
          diffuseColor.rgb*=mix(vec3(1.0),seasonTint,0.55);
          diffuseColor.rgb=mix(diffuseColor.rgb,vec3(0.78,0.83,0.88),snowCover*0.58);
          diffuseColor.rgb*=mix(vec3(1.0),vec3(0.56,0.72,0.80),cSh*0.78);
        `).replace("#include <fog_fragment>",`
          #ifdef USE_FOG
            float dFog=smoothstep(14.,465.,vFogDepth);
            gl_FragColor.rgb=mix(gl_FragColor.rgb,fogColor,dFog*.92);
          #endif
        `);
    };
    out.material.customProgramCacheKey=()=>"castlePastureDetailsGhibliV4";
    return out;
  }

  function makeTerrain(s,kit){
    const {root,mobile}=s,width=950,nx=mobile?90:140,nz=mobile?62:100;
    const geo=new THREE.PlaneGeometry(width,section,nx,nz);geo.rotateX(-Math.PI/2);
    const p=geo.attributes.position,uv=geo.attributes.uv,col=new Float32Array(p.count*3);
    // Kazuo Oga / Ghibli gouache highland palette: velvety emerald lows -> lush alpine meadow -> warm sunlit sage-gold crests.
    const color=new THREE.Color(),damp=linear(0x435943),sedge=linear(0x637650),dry=linear(0x858957),soil=linear(0x807054);
    for(let i=0;i<p.count;i++){
      // Concentrate detail where the walking camera can see the joins of grass and ground.
      const u=p.getX(i)/(width*.5),x=Math.sign(u)*Math.pow(Math.abs(u),1.48)*width*.5,z=p.getZ(i),f=z/section;
      const broad=pastureNoise(x/22,f*14,14,83),bank=pastureNoise(x/47,f*7,7,19);
      const sun=smooth(broad,.20,.82),wear=smooth(pastureNoise(x/12,f*29,29,51),.58,.86);
      const tussocks=pastureNoise(x/6.5,f*57,57,19);
      color.copy(damp).lerp(sedge,sun).lerp(dry,smooth(bank,.34,.84)*.72).lerp(soil,wear*.36).multiplyScalar(.90+tussocks*.20);
      col.set([color.r,color.g,color.b],i*3);p.setXYZ(i,x,heightAt(x,z),z);
      uv.setXY(i,x/2.7,f*119);
    }
    geo.setAttribute("color",new THREE.BufferAttribute(col,3));
    // Sample normals in world units so the end of a strip and the next strip match.
    const norm=geo.attributes.normal;
    for(let i=0;i<p.count;i++){
      const x=p.getX(i),z=p.getZ(i);
      const n=v(heightAt(x-.35,z)-heightAt(x+.35,z),.70,heightAt(x,z-.35)-heightAt(x,z+.35)).normalize();
      norm.setXYZ(i,n.x,n.y,n.z);
    }
    const turf=new THREE.TextureLoader().load("assets/meadow/leafy-grass.jpg");
    turf.wrapS=turf.wrapT=THREE.RepeatWrapping;turf.colorSpace=THREE.SRGBColorSpace;
    turf.anisotropy=Math.min(8,renderer.capabilities.getMaxAnisotropy());
    const mat=new THREE.MeshLambertMaterial({vertexColors:true,map:turf});
    const contacts=Array.from({length:4},()=>new THREE.Vector4());
    s.passingCloud=Array.from({length:8},()=>new THREE.Vector4(0,0,1,1));
    const shared={
      clock:{value:0},travel:{value:0},contacts,
      giantBirdShadow:{value:new THREE.Vector4(0,0,1,0)},
      seasonTint:{value:new THREE.Vector3(1,1,1)},
      snowCover:{value:0}
    };
    mat.onBeforeCompile=shader=>{
      const vars="varying vec3 pastureWorldPos;varying vec2 pastureLocal;varying vec3 pastureWorldNorm;\n";
      shader.uniforms.clawContact={value:contacts};
      shader.uniforms.passingCloud={value:s.passingCloud};
      shader.uniforms.giantBirdShadow=shared.giantBirdShadow;
      shader.uniforms.seasonTint=shared.seasonTint;
      shader.uniforms.snowCover=shared.snowCover;
      shader.uniforms.pastureClock=shared.clock;
      shader.uniforms.pastureTravel=shared.travel;
      shader.uniforms.sunDirection={value:sun.position};
      shader.vertexShader=vars+shader.vertexShader.replace("#include <begin_vertex>",`
        #include <begin_vertex>
        pastureLocal=position.xz;
        pastureWorldPos=(modelMatrix*vec4(position,1.0)).xyz;
        pastureWorldNorm=normalize(mat3(modelMatrix)*objectNormal);`);
      shader.fragmentShader=vars+`uniform vec4 clawContact[4];uniform float pastureClock,pastureTravel,snowCover;uniform vec3 sunDirection,seasonTint;\n${pastureAtmosphereGLSL}\n`+
        shader.fragmentShader.replace("#include <map_fragment>",`
          vec2 local=pastureLocal;
          vec2 groundXZ=vec2(pastureWorldPos.x,pastureWorldPos.z-pastureTravel);
          vec2 under=local*vec2(.106,.03125)+vec2(local.y*.025,-local.x*.066)+.31;
          vec3 leaf=texture2D(map,vMapUv).rgb;
          vec3 earth=texture2D(map,under).rgb;
          float grit=dot(leaf,vec3(.35,.51,.14));
          float sod=dot(earth,vec3(.29,.56,.15));
          float soilMask=texture2D(map,vec2(local.x*.034,local.y*.01875)+.24).r;

          // Painterly Kazuo Oga gouache grass carpet: broad color strokes + wind-combed grass grain.
          float brush=pFbm(groundXZ*0.024);
          vec2 combed=vec2(dot(groundXZ,vec2(0.8819,0.4714)),dot(groundXZ,vec2(-0.4714,0.8819)));
          float strokeGrain=pNoise(combed*vec2(0.14,0.62)+vec2(brush*2.2));
          float tuftMicro=pNoise(combed*vec2(0.55,1.85));
          diffuseColor.rgb*=0.62+0.42*sod+grit*(0.32+0.34*smoothstep(.26,.58,soilMask));
          diffuseColor.rgb*=mix(vec3(0.84,1.00,0.92),vec3(1.14,1.08,0.82),smoothstep(0.24,0.78,brush));
          diffuseColor.rgb*=0.86+0.20*strokeGrain+0.08*tuftMicro;

          // Subtle warm alpine soil/mineral accents on worn crests (keeps tactile depth without looking muddy).
          float mineral=smoothstep(.52,.66,soilMask)*smoothstep(.14,.28,sod);
          diffuseColor.rgb=mix(diffuseColor.rgb,diffuseColor.rgb*vec3(1.12,1.01,0.84),mineral*.52);

          // Miyazaki slope hue shift: shadowed hill backs lean cool emerald-teal; sunlit slopes glow warm sage-gold.
          vec3 sunDir=normalize(sunDirection);
          float sunFace=clamp(dot(normalize(pastureWorldNorm),sunDir)*0.5+0.5,0.0,1.0);
          diffuseColor.rgb*=mix(vec3(0.76,0.95,0.96),vec3(1.10,1.06,0.87),smoothstep(0.32,0.82,sunFace));

          // Macro drifting Ghibli cumulus cloud shadows & synchronized sweeping wind-wave sheen!
          float cloudSh=sampleCloudShadow(groundXZ,pastureClock);
          float wWave=sampleWindWave(groundXZ,pastureClock);
          vec3 viewDir=normalize(cameraPosition-pastureWorldPos);
          float velvet=0.55+0.45*pow(1.0-max(0.0,dot(viewDir,normalize(pastureWorldNorm))),1.6);
          float sunlit=1.0-cloudSh*0.80;
          // Sweeping sunlit "grass sea waves" (风吹草浪) clearly readable from both 75m roof & overview.
          diffuseColor.rgb=mix(diffuseColor.rgb,diffuseColor.rgb*vec3(1.17,1.12,0.84)+vec3(0.014,0.017,0.006),wWave*velvet*sunlit*0.36);

          // Clustered sunlit alpine wildflower patches painted into the meadow shader (zero extra draw calls).
          float meadowZone=smoothstep(18.0,42.0,abs(pastureWorldPos.x))*(1.0-mineral);
          float patchNoise=pFbm(groundXZ*0.036+vec2(4.2,8.7));
          float flowerPatch=smoothstep(0.54,0.72,patchNoise)*meadowZone;
          float fCell=pHash(floor(groundXZ*0.85));
          float fDot=smoothstep(0.82,0.95,fCell)*flowerPatch;
          vec3 petalCol=mix(vec3(0.95,0.92,0.78),vec3(0.96,0.83,0.38),step(0.89,fCell));
          petalCol=mix(petalCol,vec3(0.64,0.80,0.95),step(0.935,fCell));
          diffuseColor.rgb=mix(diffuseColor.rgb,petalCol,fDot*0.36);

          // Cool cerulean-teal cloud shadow across the valley (never grey/muddy shadow!).
          diffuseColor.rgb*=mix(vec3(1.0),vec3(0.55,0.71,0.78),cloudSh*0.80);

          // Castle body & 4 dynamic mechanical claw contact shadows + trampled-earth footprint under claws.
          vec2 cGround=sampleCastleGround(pastureWorldPos.xz,clawContact);
          diffuseColor.rgb*=seasonTint;
          float snowMask=snowCover*smoothstep(0.12,0.58,pFbm(groundXZ*0.022)*0.65+0.42);
          diffuseColor.rgb=mix(diffuseColor.rgb,vec3(0.80,0.85,0.91),snowMask*0.92);
          diffuseColor.rgb=mix(diffuseColor.rgb,vec3(0.24,0.20,0.13),cGround.y*0.52);
          diffuseColor.rgb*=1.0-cGround.x*(1.-cloudSh*.56);
        `).replace("#include <fog_fragment>",`
          #ifdef USE_FOG
            float falloff=smoothstep(15.,475.,vFogDepth);
            gl_FragColor.rgb=mix(gl_FragColor.rgb,fogColor,falloff*.93);
          #endif
        `);
    };
    mat.customProgramCacheKey=()=>"castleGhibliPastureV4";
    const grass=grassClumps(s,shared),details=pastureDetails(s,kit,shared);
    const tiles=[-1,0,1].map(i=>{
      const tile=new THREE.Group();tile.name="movingMeadowSection";root.add(tile);
      const ground=mesh(tile,geo,mat,"meadowGrassTerrain");ground.receiveShadow=false;
      mesh(tile,details.geometry,details.material,details.name);
      grass.mount(tile);
      return {tile,origin:section*i};
    });
    return {tiles,contacts,clock:shared.clock,travel:shared.travel,shared};
  }
  function cloudTexture(r){
    const canvas=document.createElement("canvas");canvas.width=256;canvas.height=128;
    const ctx=canvas.getContext("2d");
    // Soft, painted edges with a blue-grey underside and a cream sunlit crest.
    for(let pass=0;pass<2;pass++){
      for(let i=0;i<30;i++){
        const f=r(),x=39+f*178,y=pass?43+r()*27:65+r()*24,shape=Math.sin(f*Math.PI);
        const rad=12+r()*15+shape*18;
        ctx.save();ctx.translate(x,y);ctx.scale(1.16,.78);
        const grad=ctx.createRadialGradient(-3,-5,1,0,0,rad);
        grad.addColorStop(0,pass?"rgba(255,248,224,.54)":"rgba(166,189,211,.44)");
        grad.addColorStop(.53,pass?"rgba(255,245,223,.28)":"rgba(181,195,215,.25)");
        grad.addColorStop(1,"rgba(223,233,242,0)");
        ctx.fillStyle=grad;ctx.fillRect(-rad,-rad,rad*2,rad*2);ctx.restore();
      }
    }
    const texture=new THREE.CanvasTexture(canvas);texture.colorSpace=THREE.SRGBColorSpace;return texture;
  }
  function mountainSky(s){
    const panorama=new THREE.TextureLoader().load("assets/castle/highland-horizon.webp");
    panorama.anisotropy=Math.min(4,renderer.capabilities.getMaxAnisotropy());
    const skyMat=new THREE.ShaderMaterial({
      uniforms:{
        landscape:{value:panorama},
        sunDirection:{value:sun.position},
        moonDirection:{value:new THREE.Vector3(48,32,-24)},
        uFogColor:{value:new THREE.Color(0xa8b5b6)},
        uSkyZenith:{value:new THREE.Color(0x2f5375)},
        uSkyHorizon:{value:new THREE.Color(0x87a0b2)},
        uGoldGlow:{value:0},
        uNightMix:{value:0},
        uSkyTime:{value:0}
      },
      side:THREE.BackSide,depthWrite:false,
      vertexShader:`varying vec3 dir;void main(){
        dir=position;
        vec4 clip=projectionMatrix*vec4(mat3(viewMatrix)*position,1.);
        gl_Position=clip.xyww;
      }`,
      fragmentShader:`
        varying vec3 dir;
        uniform sampler2D landscape;
        uniform vec3 sunDirection,moonDirection,uFogColor,uSkyZenith,uSkyHorizon;
        uniform float uGoldGlow,uNightMix,uSkyTime;
        float starHash(vec3 p){
          p=fract(p*0.3183099+vec3(0.1,0.2,0.3));
          p*=17.0;
          return fract(p.x*p.y*p.z*(p.x+p.y+p.z));
        }
        void main(){
          vec3 ray=normalize(dir);
          float up=max(ray.y,0.);
          float haze=exp(-up*4.4);
          vec3 blue=mix(uSkyZenith,uSkyHorizon,haze);
          blue=mix(blue,uSkyZenith*0.86,smoothstep(.28,1.,up)*.55);
          // Sun disc + warm atmospheric Mie scatter
          vec3 sDir=normalize(sunDirection);
          float sDot=max(0.,dot(ray,sDir));
          float sunVis=smoothstep(-0.08,0.12,sDir.y)*(1.0-uNightMix*0.85);
          blue+=mix(vec3(.095,.072,.048),vec3(.38,.20,.08),uGoldGlow)*pow(sDot,10.)*sunVis;
          blue+=vec3(1.15,.98,.78)*smoothstep(0.9985,0.9996,sDot)*sunVis;
          // Moon disc + silver halo + crisp twinkling stars at dusk/night
          vec3 mDir=normalize(moonDirection);
          float mDot=max(0.,dot(ray,mDir));
          float moonVis=smoothstep(-0.04,0.14,mDir.y)*smoothstep(0.18,0.82,uNightMix);
          blue+=vec3(.12,.16,.24)*pow(mDot,24.)*moonVis;
          blue+=vec3(.88,.93,1.0)*smoothstep(0.9988,0.9996,mDot)*moonVis;
          if(uNightMix>0.12&&ray.y>0.04){
            vec3 sp=ray*190.0;
            vec3 cell=floor(sp);
            vec3 f=fract(sp)-0.5;
            float h=starHash(cell);
            if(h>0.990){
              float r2=dot(f,f);
              float pinpoint=smoothstep(0.055,0.002,r2);
              float tw=0.52+0.48*sin(uSkyTime*(1.8+fract(h*91.0)*3.2)+h*62.8);
              blue+=vec3(0.82,0.90,1.0)*pinpoint*tw*smoothstep(0.04,0.24,ray.y)*smoothstep(0.12,0.75,uNightMix)*1.15;
            }
          }
          // Retain the painted alpine snow-peak panorama and let its sunlit summits glow cleanly above the horizon.
          float az=atan(ray.x,ray.z)/6.2831853+.5;
          float h=clamp(.17+1.16*asin(ray.y),.012,.993);
          vec3 mountain=texture2D(landscape,vec2(.003+.994*(1.-abs(mod(az*2.+.37,2.)-1.)),h)).rgb;
          float stone=dot(mountain,vec3(.21,.72,.07));
          float snowBright=smoothstep(0.54,0.82,stone);
          mountain=mix(mountain,stone*vec3(.93,.99,1.06),.18);
          // Warm alpenglow on painted snow summits at dusk & crisp moonlit silver-blue at night
          mountain=mix(mountain,mountain*mix(vec3(1.12,0.88,0.74),vec3(1.32,0.96,0.72),snowBright),uGoldGlow*0.68);
          mountain=mix(mountain,mountain*mix(vec3(0.22,0.30,0.46),vec3(0.46,0.58,0.78),snowBright),uNightMix*0.84);
          blue=mix(blue,mountain,1.-smoothstep(.058,.118,ray.y));
          // Horizon seamlessly linked to live scene.fog.color (no hardcoded mismatch!)
          blue=mix(blue,uFogColor,1.-smoothstep(-.19,-.040,ray.y));
          gl_FragColor=vec4(blue,1.);
        }`
    });
    skyMat.map=panorama;
    const shell=mesh(s.root,new THREE.SphereGeometry(1,48,32),skyMat,"castleHighlandSky");
    shell.frustumCulled=false;shell.renderOrder=-990;
    return skyMat;
  }

  function createCastleAir(s){
    const airMaterial=new THREE.ShaderMaterial({
      uniforms:{
        sceneDepth:{value:null},
        invProjection:{value:new THREE.Matrix4()},
        cameraWorld:{value:new THREE.Matrix4()},
        uFogColor:{value:new THREE.Color(0xa8b5b6)},
        uSunDir:{value:sun.position},
        uAirDensity:{value:0.30},
        uGoldGlow:{value:0},
        uTime:{value:0}
      },
      depthTest:false,depthWrite:false,
      vertexShader:`varying vec2 vUv;void main(){vUv=uv;gl_Position=vec4(position.xy,0.,1.);}`,
      fragmentShader:`
        varying vec2 vUv;
        uniform sampler2D sceneDepth;
        uniform mat4 invProjection,cameraWorld;
        uniform vec3 uFogColor,uSunDir;
        uniform float uAirDensity,uGoldGlow,uTime;
        void main(){
          float d=texture2D(sceneDepth,vUv).r;
          vec4 ndc=vec4(vUv*2.0-1.0,d*2.0-1.0,1.0);
          vec4 viewP=invProjection*ndc;
          viewP.xyz/=max(1e-5,viewP.w);
          float dist=length(viewP.xyz);
          vec3 worldP=(cameraWorld*vec4(viewP.xyz,1.0)).xyz;
          vec3 rayDir=normalize(worldP-cameraPosition);
          // Volumetric alpine valley mist: thicker down in the pasture basin, lighter up around the castle roof.
          float basin=1.0-smoothstep(-58.0,8.0,worldP.y);
          float depthFade=smoothstep(18.0,320.0,dist);
          float skyCut=step(d,0.99995);
          float sunAlign=pow(max(0.0,dot(rayDir,normalize(uSunDir))),5.0);
          vec3 mistCol=mix(uFogColor,mix(vec3(0.92,0.88,0.78),vec3(1.0,0.72,0.42),uGoldGlow),sunAlign*0.42);
          float wave=0.88+0.12*sin(worldP.x*0.025+uTime*0.35)*cos(worldP.z*0.022-uTime*0.28);
          float alpha=clamp(depthFade*(0.16+0.34*basin)*uAirDensity*wave*skyCut,0.0,0.52);
          gl_FragColor=vec4(mistCol*alpha,alpha);
        }`
    });
    const fallback=new THREE.Object3D();fallback.visible=false;
    return {airMaterial,fallback,fxDisabled:false};
  }

  function atmosphere(s){
    const sky=mountainSky(s),clock={value:0};
    const atlas=new THREE.TextureLoader().load("assets/castle/alpine-clouds.webp");
    atlas.anisotropy=Math.min(4,renderer.capabilities.getMaxAnisotropy());
    sky.addEventListener("dispose",()=>atlas.dispose());
    const geo=new THREE.PlaneGeometry(1,1);
    const vertexShader=`
      varying vec2 cloudUv;
      void main(){
        cloudUv=uv;
        vec4 clip=projectionMatrix*modelViewMatrix*vec4(position,1.);
        // Keep high clouds before the sky and behind all nearby scenery, including chimney smoke.
        clip.z=clip.w*.99994;
        gl_Position=clip;
      }`;
    const fragmentShader=`
      varying vec2 cloudUv;
      uniform sampler2D cloudArt;
      uniform float skyTime,phase,strength,depthTint,ruffle;
      uniform vec2 cell;
      uniform vec3 cloudTint,uFogColor;
      void main(){
        vec2 uv=cloudUv;
        float time=skyTime*.45+phase;
        vec2 fold=vec2(
          sin(uv.y*14.+uv.x*8.+time)+.37*cos(uv.x*33.-uv.y*25.-time*1.52),
          cos(uv.x*17.-uv.y*6.-time*.81)+.41*sin(uv.y*29.+uv.x*17.+time*1.49)
        );
        uv+=fold*ruffle*mix(.46,1.,smoothstep(.15,.78,uv.y));
        if(any(lessThan(uv,vec2(0.)))||any(greaterThan(uv,vec2(1.))))discard;
        vec4 texel=texture2D(cloudArt,(cell+uv)*.5);
        float soft=clamp(texel.a-(.025+.021*sin(uv.x*27.+time))*ruffle*36.,0.,1.);
        if(soft<.006)discard;
        vec3 cloudLight=mix(vec3(.62,.70,.79),vec3(.91,.91,.90),smoothstep(.13,.85,uv.y))*cloudTint;
        vec3 tone=mix(texel.rgb*cloudLight,uFogColor,depthTint);
        gl_FragColor=vec4(tone,soft*strength);
      }`;
    // X and Z are world positions, Y is above the roof. Low cumulus, distant banks, and
    // high cirrus drift at different speeds. The wide skirts crossfade at the wrap line.
    const formations=[
      [-174,205,-438,385,324,0,.98,1.72,.42],
      [155,143,-395,304,201,1,.94,1.24,.33],
      [416,189,-271,339,226,1,.95,1.48,.52],
      [430,234,103,338,286,0,.97,1.78,.31],
      [267,207,343,421,280,1,.99,1.59,.41],
      [-82,162,365,304,260,0,.96,1.37,.54],
      [-347,156,249,402,232,1,.98,1.59,.32],
      [-440,218,-19,362,273,0,.96,1.64,.53],
      [-328,119,-469,304,154,2,.77,1.20,.47],
      [73,107,-655,411,175,2,.85,1.32,.40],
      [585,115,-112,408,187,2,.85,1.15,.39],
      [517,111,545,398,190,2,.88,1.24,.54],
      [97,110,650,421,205,2,.85,1.47,.51],
      [-520,109,521,407,184,2,.82,1.28,.46],
      [-653,116,-266,411,191,2,.85,1.30,.29],
      [-12,392,-476,569,245,3,.63,2.96,.88],
      [520,440,-118,675,277,3,.53,3.23,.72],
      [191,451,518,582,233,3,.62,3.04,.68],
      [-473,387,332,600,254,3,.60,3.31,.79],
      [-412,404,-262,591,225,3,.62,3.12,.87],
      [215,194,-889,364,264,0,.88,1.41,.53],
      [-325,155,-845,423,226,1,.96,1.58,.47],
      [-86,407,886,658,266,3,.63,3.04,.81],
      [-325,146,88,164,108,1,.85,1.48,.40],
      [-435,159,182,245,128,0,.88,1.63,.53],
      [-266,133,36,139,94,1,.83,1.39,.41]
    ];
    const cloudTint={value:new THREE.Color(1,1,1)},uFogColor={value:new THREE.Color(0xa8b5b6)};
    const clouds=formations.map(([x,y,z,w,h,tile,alpha,vx,vz],i)=>{
      const mat=new THREE.ShaderMaterial({vertexShader,fragmentShader,transparent:true,side:THREE.DoubleSide,depthWrite:false,
        uniforms:{cloudArt:{value:atlas},skyTime:clock,phase:{value:i*1.74+.31},
          cell:{value:new THREE.Vector2(tile%2,1-Math.floor(tile/2))},strength:{value:0},depthTint:{value:0},
          ruffle:{value:tile===3?.019:.010+(i%5)*.0015},cloudTint,uFogColor}});
      const cloud=mesh(s.root,geo,mat,"castleDriftingCloud");
      cloud.scale.set(w,h,1);cloud.frustumCulled=false;cloud.renderOrder=-950;
      return {cloud,x,y,z,vx,vz,alpha,tile,roll:.09*Math.sin(i*2.13),cx:x,cz:z,rad:999};
    });
    const shadowCandidates=[];
    // Independent wind and the castle's travel create parallax between the three altitude bands.
    function advance(t,travelled,cloudBoost=1){
      clock.value=t;
      sky.uniforms.uSkyTime.value=t;
      uFogColor.value.copy(scene.fog.color);
      sky.uniforms.uFogColor.value.copy(scene.fog.color);
      shadowCandidates.length=0;
      for(const item of clouds){
        const {cloud,x,y,z,vx,vz,alpha,tile,roll}=item;
        const cx=wrap(x+vx*t+1024,2048)-1024;
        const cz=wrap(z+vz*t+travelled+1024,2048)-1024;
        const radius=Math.hypot(cx,cz);
        item.cx=cx;item.cz=cz;item.rad=radius;
        const close=tile===3?1:smooth(radius,102,235);
        cloud.position.set(cx,y+Math.sin(t*.083+x*.013)*3.1,cz);
        cloud.rotation.set(0,Math.atan2(-cx,-cz),roll,"YXZ");
        cloud.material.uniforms.strength.value=Math.min(1,alpha*cloudBoost)*close*(1-smooth(radius,725,1005));
        cloud.material.uniforms.depthTint.value=smooth(radius,400,985)*.33;
        cloud.visible=cloud.material.uniforms.strength.value>.007;
        if(tile!==3&&cloud.visible)shadowCandidates.push(item);
      }
      // Pick the 8 closest low/mid clouds to cast synchronized ground shadows across the pasture.
      shadowCandidates.sort((a,b)=>a.rad-b.rad);
      const sy=Math.max(12,sun.position.y);
      for(let i=0;i<8;i++){
        const c=shadowCandidates[i];
        if(c){
          const height=c.cloud.position.y-groundY;
          s.passingCloud[i].set(
            c.cx-sun.position.x/sy*height,
            c.cz-travelled-sun.position.z/sy*height,
            c.cloud.scale.x*.52,c.cloud.scale.y*.60
          );
        }else{
          s.passingCloud[i].set(9999,9999,1,1);
        }
      }
    }
    return {advance,sky,cloudTint,steamMap:cloudTexture(s.r)};
  }
  function primitives(batch){
    const shape=new THREE.Shape();shape.moveTo(-.5,-.5);shape.lineTo(.5,-.5);shape.lineTo(.5,.16);shape.quadraticCurveTo(.5,.53,0,.53);shape.quadraticCurveTo(-.5,.53,-.5,.16);shape.closePath();
    const gable=new THREE.Shape();gable.moveTo(-.5,0);gable.lineTo(.5,0);gable.lineTo(0,1);gable.closePath();
    const extrude=shape=>new THREE.ExtrudeGeometry(shape,{depth:1,bevelEnabled:false,curveSegments:6}).translate(0,0,-.5);
    const cylinder=new THREE.CylinderGeometry(.5,.5,1,14).toNonIndexed();
    const cone=new THREE.CylinderGeometry(.025,.5,1,14).toNonIndexed();
    const arch=extrude(shape),roof=extrude(gable),petal=new THREE.OctahedronGeometry(1);
    return {batch,cylinder,cone,arch,gable:roof,petal,dispose(){[cylinder,cone,arch,roof,petal].forEach(g=>g.dispose());}};
  }
  function builder(kit){
    const b=kit.batch(),up=new THREE.Vector3(0,1,0),q=new THREE.Quaternion(),e=new THREE.Euler();
    const rod=(a,c,w,color,round=false)=>{
      const d=new THREE.Vector3().subVectors(c,a),len=d.length();
      const mid=new THREE.Vector3().addVectors(a,c).multiplyScalar(.5);
      e.setFromQuaternion(q.setFromUnitVectors(up,d.normalize()));
      b.add(round?kit.cylinder:"box",color,mid.x,mid.y,mid.z,w,len,w,e.x,e.y,e.z);
    };
    const cyl=(col,x,y,z,w,h,d=w,rx=0,ry=0,rz=0)=>b.add(kit.cylinder,col,x,y,z,w,h,d,rx,ry,rz);
    return {b,rod,cyl};
  }
  const v=(x,y,z)=>new THREE.Vector3(x,y,z);
  function windowAt(b,kit,x,y,z,w,h,angle){
    const front=(d)=>[x+Math.sin(angle)*d,y,z+Math.cos(angle)*d];
    b.add(kit.arch,wood,x,y,z,w,h,.18,0,angle,0);
    b.add(kit.arch,0x523d34,...front(.108),w*.82,h*.86,.048,0,angle,0);
    b.add(kit.arch,gold,...front(.139),w*.64,h*.72,.025,0,angle,0);
    const [px,,pz]=front(.165);
    b.box(0x845b38,px,y-.025,pz,w*.64,.055,.062,0,angle,0);
    b.box(0x845b38,px,y-.028,pz,.052,h*.73,.062,0,angle,0);
    b.box(brass,x,y-h*.50,z,w*1.19,.082,.28,0,angle,0);
  }
  function outerSkin(shells,point,out){
    const ray=new THREE.Raycaster(point.clone().addScaledVector(out,70),out.clone().negate(),0,125);
    return ray.intersectObjects(shells,false)[0];
  }
  // Inset each atlas quadrant and mirror adjacent cells so close views never sample another material.
  function weathered(material,armor=false,houseFinish=null){
    material.onBeforeCompile=shader=>{
      shader.uniforms.castleAtlas={value:material.map};
      if(houseFinish&&!houseFinish.timber){
        shader.uniforms.plasterTint={value:linear(houseFinish.wall)};
        shader.uniforms.roofTint={value:linear(houseFinish.roof)};
        shader.uniforms.doorTint={value:linear(houseFinish.door)};
        shader.uniforms.surfaceSeed={value:houseFinish.seed};
      }
      const decl="varying vec3 cPos; varying vec3 cNormal; varying vec3 cTint;\n"+(armor?"varying float cContact,cMineral;\n":"");
      shader.vertexShader=decl+(armor?"attribute float forgeContact,mineralSkin;\n":"")+shader.vertexShader.replace("#include <begin_vertex>",
        "#include <begin_vertex>\n cPos=position; cNormal=normal; cTint=color;"+(armor?" cContact=forgeContact;cMineral=mineralSkin;":""));
      const f=houseFinish;
      const same=(rgb)=>{const c=linear(rgb);return 'distance(cTint,vec3('+[c.r,c.g,c.b].map(n=>n.toFixed(5)).join(',')+'))<0.002';};
      shader.fragmentShader=decl+`
        uniform sampler2D castleAtlas; uniform vec3 plasterTint,roofTint,doorTint; uniform float surfaceSeed;
        vec2 folded(vec2 p){return .009+.982*(1.0-abs(mod(p,2.0)-1.0));}
        vec3 surfaceSample(vec2 uv,vec2 quadrant){
          vec3 s=texture2D(castleAtlas,(folded(uv)+quadrant)*.5).rgb;
          return s*s;
        }
        float paintBrush(vec3 p){
          vec3 q=p*0.21;
          float a=sin(q.x*1.7+cos(q.y*1.3+q.z*0.9));
          float b=cos(q.z*1.5-sin(q.x*1.1+q.y*1.6));
          return 0.5+0.5*(a*0.55+b*0.45);
        }
      `+shader.fragmentShader.replace("#include <color_fragment>",`
        #include <color_fragment>
        vec3 n=normalize(cNormal);
        vec2 side=abs(n.z)>.66?cPos.xy:vec2(cPos.z,cPos.y);
        vec3 weights=pow(abs(n),vec3(3.0)); weights/=max(.001,dot(weights,vec3(1.0)));
        vec3 pat=surfaceSample(cPos.zy*.096,vec2(0.,1.))*weights.x+
                 surfaceSample(cPos.xz*.096+.31,vec2(0.,1.))*weights.y+
                 surfaceSample(cPos.xy*.096+.17,vec2(0.,1.))*weights.z;
        float ferric=clamp(dot(pat,vec3(.70,.23,.07))*2.2,0.,1.);
        float brush=paintBrush(cPos+vec3(surfaceSeed*5.0));
        ${f?.timber?`
          vec2 grainUv=${f.timber==="vertical"?"vec2(side.x*.82,side.y*.30)":"vec2(side.y*.74,side.x*.25+cPos.z*.12)"};
          vec3 woodGrain=surfaceSample(grainUv,vec2(0.,0.));
          diffuseColor.rgb=cTint*(.66+1.15*dot(woodGrain,vec3(.35,.53,.12)))+woodGrain*.14;
          diffuseColor.rgb*=mix(.92,1.08,brush);
          ${f.timber==="board"?`
            float woodValue=dot(woodGrain,vec3(.35,.53,.12));
            diffuseColor.rgb=mix(cTint,vec3(.242,.251,.259),.54)*(.59+woodValue*1.5)*mix(.86,1.13,brush);
            float fibers=sin(cPos.y*267.+sin(cPos.x*4.+cPos.y*29.)*1.4);
            float wideGrain=sin(cPos.y*82.+sin(cPos.x*2.1+cPos.y*18.)*1.2);
            diffuseColor.rgb*=.93+.063*wideGrain+.045*fibers;
            float row=floor((cPos.y+.045)*12.);
            float fromEnd=row-mod(row,2.)<row?1.+cPos.x:1.-cPos.x;
            float split=fract(sin(row*27.16+1.)*4358.54);
            float seamY=(row+.47)/12.-.045+sin(cPos.x*18.+row)*.005+cos(cPos.x*47.+row*.6)*.0019;
            float longCheck=1.-smoothstep(.14+split*.48,.25+split*.54,fromEnd);
            float darkSeam=(1.-smoothstep(.001,.0045,abs(cPos.y-seamY)))*longCheck;
            float raisedEdge=(1.-smoothstep(.001,.003,abs(cPos.y-seamY-.006)))*longCheck;
            diffuseColor.rgb=diffuseColor.rgb*(1.-darkSeam*.59)+vec3(.095,.096,.089)*raisedEdge;
            float endFace=smoothstep(.48,.82,abs(n.x))*(1.-smoothstep(.35,.64,abs(n.z)));
            vec2 endUv=vec2((cPos.z+.019)*7.,fract(cPos.y*4.78+.017));
            float boardRow=floor(cPos.y*4.78+.017);
            vec2 core=vec2(.19*sin(boardRow*3.2),-.19+.14*cos(boardRow*2.8));
            float radial=length((endUv-core)*vec2(1.08,.86));
            float endRings=sin(radial*(54.+7.*sin(boardRow*1.7))+1.1*sin(radial*17.)+.6*cos(cPos.z*71.+boardRow));
            float splitRay=1.-smoothstep(.016,.045,abs(endUv.x-.33*endUv.y+.074*sin(boardRow*2.4)));
            vec3 cutWood=diffuseColor.rgb*mix(.87,1.13,.5+endRings*.5)*mix(1.,.53,splitRay);
            diffuseColor.rgb=mix(diffuseColor.rgb,cutWood,endFace);
          `:""}
        `:armor?`
          float oxide=smoothstep(.009,.094,pat.r-pat.b*.86)*smoothstep(.058,.27,ferric);
          vec3 steel=cTint*(.68+1.8*ferric)+vec3(.006,.009,.012)*(1.0-oxide);
          vec3 oxidized=mix(cTint*(.73+1.52*ferric),pat*vec3(.52,.60,.68),.19);
          // The atlas carries rust and hammer marks. Broad pigment variation only shifts the base tone.
          float underside=1.0-smoothstep(-.73,-.03,n.y);
          diffuseColor.rgb=mix(steel,oxidized,oxide)*mix(.92,.69,underside)
                           *mix(.70,1.0,cContact)*mix(.93,1.07,brush);
          vec3 plasterGrain=surfaceSample(cPos.xy*.19+cPos.z*.08,vec2(1.,1.));
          float lime=dot(plasterGrain,vec3(.32,.52,.16));
          float run=paintBrush(vec3(cPos.x*5.1,cPos.y*.32,cPos.z*5.1));
          float rainStain=smoothstep(.49,.79,run)*(1.-smoothstep(.10,.91,n.y));
          float chalk=clamp(.62+.51*lime+.22*brush-.24*rainStain,.42,1.1);
          diffuseColor.rgb=mix(diffuseColor.rgb,cTint*chalk*mix(.65,1.,cContact),cMineral);
        `:f?`
          if(distance(cTint,plasterTint)<.002){
            diffuseColor.rgb=surfaceSample(side*.21+vec2(surfaceSeed,.13),vec2(1.,1.))*.84*mix(.94,1.06,brush);
          }else if(distance(cTint,roofTint)<.002){
            diffuseColor.rgb=surfaceSample(vec2(cPos.z*.24,cPos.y*.30)+.11,vec2(1.,0.))*.90*mix(.93,1.07,brush);
          }else if(${same(wood)}||${same(0x705549)}||distance(cTint,doorTint)<.002){
            diffuseColor.rgb=mix(cTint,surfaceSample(side*.38,vec2(0.,0.)),.58)*mix(.93,1.07,brush);
          }else{diffuseColor.rgb*=(.78+.52*ferric)*mix(.94,1.06,brush);}
        `:`diffuseColor.rgb*=(.76+.62*ferric)*mix(.93,1.07,brush);`}
      `).replace("#include <roughnessmap_fragment>",`#include <roughnessmap_fragment>
        ${armor?"roughnessFactor=mix(mix(.51,.87,oxide)+.08*(1.0-cContact),.91,cMineral);":"roughnessFactor=clamp(roughnessFactor+.28*ferric-.12,.42,.96);"}`).replace("#include <metalnessmap_fragment>",`#include <metalnessmap_fragment>
        metalnessFactor*=${armor?"mix(1.0,.34,oxide)*(1.-.96*cMineral)":"1.0-.70*ferric"};`).replace("#include <aomap_fragment>",`
        #include <aomap_fragment>
        vec3 pViewDir=normalize(vViewPosition);
        float rimNdotV=abs(dot(normal,pViewDir));
        // Subtle broken hand-inked Ghibli silhouette accent (never a uniform cartoon outline).
        float inkBreak=smoothstep(.26,.78,paintBrush(cPos*1.45));
        float inkRim=pow(clamp(1.0-rimNdotV,0.0,1.0),3.4)*inkBreak*${armor?".22":".18"};
        reflectedLight.directDiffuse*=1.0-inkRim*.65;
        reflectedLight.indirectDiffuse*=1.0-inkRim*.45;
        ${armor?`
          reflectedLight.indirectDiffuse*=mix(.64,1.0,cContact);
          reflectedLight.indirectSpecular*=cContact;
          reflectedLight.directDiffuse*=.91;
          reflectedLight.directSpecular*=mix(.48,.8,oxide);
        `:""}
      `).replace("#include <tonemapping_fragment>",`${armor?"gl_FragColor.rgb=mix(gl_FragColor.rgb,vec3(dot(gl_FragColor.rgb,vec3(.299,.587,.114)))*vec3(1.012,1.,.998),.86*cMineral)*mix(1.,.60,cMineral);":""}
        #include <tonemapping_fragment>
      `).replace("#include <normal_fragment_maps>",`
        #include <normal_fragment_maps>
        vec3 dpX=dFdx(-vViewPosition),dpY=dFdy(-vViewPosition);
        vec3 axisX=cross(dpY,normal),axisY=cross(normal,dpX);
        float det=dot(dpX,axisX);
        float relief=dot(diffuseColor.rgb,vec3(.31,.54,.15));
        normal=normalize(abs(det)*normal-sign(det)*${armor?".095":".058"}*(dFdx(relief)*axisX+dFdy(relief)*axisY)+normal*.000001);
      `);
    };
    material.customProgramCacheKey=()=>armor?"castlePainterlyIronV6":houseFinish?.timber?"castlePainterlyWoodV4:"+houseFinish.timber:houseFinish?"castlePainterlyDwellingV4":"castlePainterlyFittingsV4";
    return material;
  }
  function finishSurface(s,object,armor=false,home=null){
    const previous=object.material;
    const mat=new THREE.MeshStandardMaterial({vertexColors:true,side:previous.side,roughness:home?.88:.78,metalness:armor?.65:(home?.04:.29)});
    if(s.reflection){
      mat.envMap=s.reflection;mat.envMapIntensity=armor?.072:(home?.008:.041);
      mat.userData.castleReflection=mat.envMapIntensity;
    }
    // The venue's disposal walk owns material textures through standard material slots.
    mat.map=s.atlas;
    weathered(mat,armor,home);
    const patch=mat.onBeforeCompile;
    mat.onBeforeCompile=shader=>{patch(shader);shader.fragmentShader=shader.fragmentShader.replace("#include <map_fragment>","");};
    object.material=mat;previous.dispose();object.castShadow=true;object.receiveShadow=true;
  }
  // These are individual offcuts on a continuous vessel. Open space between repairs
  // is the original forged skin. No edge of the tessellation is a sheet-metal joint.
  const offcuts=[
    [[-.86,-.44],[-.31,-.53],[.19,-.39],[.89,-.35],[.76,.18],[.51,.22],[.39,.59],[-.46,.42],[-.78,.21]],
    [[-.83,-.31],[-.63,-.67],[-.15,-.54],[.12,-.31],[.70,-.35],[.83,.17],[.23,.36],[.08,.62],[-.69,.47]],
    [[-.89,-.19],[-.43,-.38],[.06,-.25],[.75,-.53],[.88,-.12],[.39,.08],[.18,.33],[-.67,.45]],
    [[-.69,-.71],[-.05,-.57],[.48,-.66],[.72,.08],[.43,.23],[.39,.67],[-.32,.49],[-.55,.36]],
    [[-.94,-.30],[-.57,-.49],[.71,-.39],[.87,-.16],[.25,.08],[.17,.31],[-.51,.29],[-.84,.47]]
  ];

  function forgedShell(s,parent,c,kit,{name,seed,scale,skin,tint,repairs,contacts}){
    // Give each vessel a repeatable repair history, independent of paint, plants or device LOD.
    let state=Math.round(seed*104729)>>>0;
    const random=()=>{state=(Math.imul(state,1664525)+1013904223)>>>0;return state/4294967296;};
    const positions=[],normals=[],colors=[],indices=[],contactLight=[],mineralSkin=[];
    // Estimate how much sky light is blocked by the adjoining vessels at each vertex.
    // It stays on the surface as the hull moves and also works with post-processing off.
    const vertex=(p,n,color,mineral=0)=>{
      const index=positions.length/3;
      positions.push(p.x,p.y,p.z);normals.push(n.x,n.y,n.z);colors.push(color.r,color.g,color.b);
      let contact=0;
      for(const {x,y,z,rx,ry,rz} of contacts){
        const dx=x-p.x,dy=y-p.y,dz=z-p.z;
        const d=(dx/rx)**2+(dy/ry)**2+(dz/rz)**2;
        if(d>1.62)continue;
        const facing=(n.x*dx+n.y*dy+n.z*dz)/Math.max(.01,Math.hypot(dx,dy,dz));
        contact=Math.max(contact,(1-smooth(d,.86,1.62))*smooth(facing,-.23,.53));
      }
      contactLight.push(1-contact*.78);mineralSkin.push(mineral);
      return index;
    };
    const pole=Math.PI*.5;
    function hammered(a,e){
      const p=skin(a,e),fade=Math.cos(e)**2;
      const dent=Math.sin(a*5+e*8+seed)*Math.cos(a*7-e*3+seed);
      const crease=Math.abs(Math.sin(a*3-e*5+seed))-.64;
      const offset=fade*Math.min(.24,scale*.028)*(.55*dent+.82*crease);
      return p.addScaledVector(v(Math.cos(e)*Math.sin(a),Math.sin(e),Math.cos(e)*Math.cos(a)),offset);
    }
    function sample(a,e){
      const p=hammered(a,e);
      const h=Math.max(-pole+.001,Math.min(pole-.001,e));
      const n=hammered(a+.0006,h).sub(hammered(a-.0006,h))
        .cross(hammered(a,h+.0006).sub(hammered(a,h-.0006))).normalize();
      return {p,n};
    }
    const around=s.mobile?64:92,up=s.mobile?40:64;
    for(let j=0;j<=up;j++){
      const e=-pole+Math.PI*j/up;
      for(let i=0;i<=around;i++){
        const a=tau*i/around,{p,n}=sample(a,e);
        const index=vertex(p,n,tint(a,e),name==="turretShell"?smooth(e+.09*Math.sin(a*3+seed),-.06,.26):0);
        if(i<around&&j<up){
          const next=index+around+1;
          indices.push(index,index+1,next,index+1,next+1,next);
        }
      }
    }

    const salvage=[0x59545a,0x916852,0x544a49,0x87817f,0x715253].map(linear);
    function layPatch(a,e,width,height,roll,underlay=null){
      const centre=v(Math.cos(e)*Math.sin(a),Math.sin(e),Math.cos(e)*Math.cos(a));
      const east=v(Math.cos(a),0,-Math.sin(a)),north=centre.clone().cross(east);
      const cos=Math.cos(roll),sin=Math.sin(roll);
      const stock=offcuts[Math.floor(random()*offcuts.length)];
      const tornSide=Math.floor(random()*stock.length);
      const tear=.62+random()*.18;
      const contour=stock.map(([x,y])=>new THREE.Vector2(
        (x+(random()-.5)*.10)*width,(y+(random()-.5)*.12)*height));
      const outline=[];
      for(const [i,q] of contour.entries()){
        outline.push(q);
        if(i!==tornSide)continue;
        const next=contour[(i+1)%contour.length];
        // A short inward bite followed by a ragged spur. The cut runs through both faces.
        outline.push(q.clone().lerp(next,.18),q.clone().lerp(next,.37).multiplyScalar(tear),
          q.clone().lerp(next,.52).multiplyScalar(.92),q.clone().lerp(next,.66).multiplyScalar(.67+tear*.22),
          q.clone().lerp(next,.84).multiplyScalar(1.02));
      }
      const foldHeading=random()*tau,foldX=Math.cos(foldHeading),foldY=Math.sin(foldHeading);
      const curlAngle=foldHeading+1.4+random()*2.7;
      const curlX=Math.cos(curlAngle),curlY=Math.sin(curlAngle);
      const gauge=Math.min(.225,scale*(.005+random()*.015));
      const creaseDepth=Math.min(.46,scale*(.015+random()*.023));
      const dentDepth=Math.min(.18,scale*(.005+random()*.010));
      const metal=tint(a,e).clone().lerp(salvage[Math.floor(random()*salvage.length)],.42+random()*.43);
      metal.multiplyScalar(.84+random()*.34);
      const edgeOxide=metal.clone().lerp(salvage[3],.2).multiplyScalar(.70);
      const undersideColor=metal.clone().multiplyScalar(.40);
      const abrasion=metal.clone().lerp(salvage[3],.63).multiplyScalar(1.08);
      const offsetX=underlay?underlay.offset.x:0,offsetY=underlay?underlay.offset.y:0;

      function plateHeight(q,u,w){
        const x=q.x/width,y=q.y/height;
        const crease=Math.abs(x*foldX+y*foldY-.14);
        const bent=Math.max(0,.56-crease)*creaseDepth;
        const curled=Math.max(0,x*curlX+y*curlY-.34)**2*creaseDepth*3.4;
        const dent=Math.exp(-((x+.23)**2+(y-.17)**2)*12)*dentDepth;
        const warp=Math.max(-gauge*.30,bent+curled-dent);
        return (underlay?underlay.seatAt(u,w):0)+warp;
      }
      function fitted(q,side){
        const u=offsetX+q.x*cos-q.y*sin,w=offsetY+q.x*sin+q.y*cos;
        const direction=centre.clone().addScaledVector(east,u).addScaledVector(north,w).normalize();
        const surface=sample(Math.atan2(direction.x,direction.z),Math.asin(THREE.MathUtils.clamp(direction.y,-1,1)));
        const thickness=gauge*(.78+.21*Math.sin(q.x*8.7+q.y*11.3+foldHeading));
        const lift=plateHeight(q,u,w);
        surface.p.addScaledVector(surface.n,lift+side*thickness);
        return surface.p;
      }
      function faceNormal(q){
        const step=.001;
        const left=fitted(new THREE.Vector2(q.x-step,q.y),1);
        const right=fitted(new THREE.Vector2(q.x+step,q.y),1);
        const bottom=fitted(new THREE.Vector2(q.x,q.y-step),1);
        const top=fitted(new THREE.Vector2(q.x,q.y+step),1);
        return right.sub(left).cross(top.sub(bottom)).normalize();
      }

      // Separate the bevel, broken edge and plate back so their normals stay sharp.
      const border=[];
      for(const [i,q] of outline.entries()){
        const next=outline[(i+1)%outline.length];
        const steps=Math.max(1,Math.ceil(q.distanceTo(next)*scale/(s.mobile?.90:.62)));
        for(let j=0;j<steps;j++)border.push(q.clone().lerp(next,j/steps));
      }
      const count=border.length,divisions=s.mobile?4:6;
      const faceRim=border.map(q=>q.clone().multiplyScalar(1-Math.min(.046,.034/(scale*q.length()))));
      const origin=new THREE.Vector2();
      const hub=vertex(fitted(origin,1),faceNormal(origin),metal);
      const backHub=vertex(fitted(origin,0),faceNormal(origin).negate(),undersideColor);
      let previous=[hub],previousBack=[backHub];
      for(let ring=1;ring<=divisions;ring++){
        const current=[],back=[];
        for(let i=0;i<count;i++){
          const q=faceRim[i].clone().multiplyScalar(ring/divisions),n=faceNormal(q);
          current.push(vertex(fitted(q,1),n,metal));
          back.push(vertex(fitted(q,0),n.negate(),undersideColor));
        }
        for(let k=0;k<count;k++){
          const next=(k+1)%count;
          if(ring===1){
            indices.push(hub,current[k],current[next],backHub,back[next],back[k]);
          }else{
            indices.push(previous[k],current[k],current[next],previous[k],current[next],previous[next]);
            indices.push(previousBack[k],back[next],back[k],previousBack[k],previousBack[next],back[next]);
          }
        }
        previous=current;previousBack=back;
      }

      function edgeQuad(a,b,c,d,colorA,colorB){
        const n=b.clone().sub(a).cross(c.clone().sub(a)).normalize();
        const i=vertex(a,n,colorA);vertex(b,n,colorB);vertex(c,n,colorB);vertex(d,n,colorA);
        indices.push(i,i+1,i+2,i,i+2,i+3);
      }
      const rimOuter=border.map(q=>fitted(q,.67));
      const rimBack=border.map(q=>fitted(q,0));
      const rimFace=faceRim.map(q=>fitted(q,1));
      for(let i=0;i<count;i++){
        const next=(i+1)%count;
        const worn=Math.sin(i*1.31+foldHeading)+.52*Math.sin(i*.67)> .48;
        edgeQuad(rimFace[i],rimOuter[i],rimOuter[next],rimFace[next],metal,worn?abrasion:edgeOxide);
        edgeQuad(rimOuter[i],rimBack[i],rimBack[next],rimOuter[next],worn?abrasion:edgeOxide,undersideColor);
        edgeQuad(rimBack[i],fitted(faceRim[i],0),fitted(faceRim[next],0),rimBack[next],undersideColor,undersideColor);
      }

      // Fasteners sit on the proud face. A torn edge can be missing its fixing entirely.
      for(const [i,start] of outline.entries()){
        const end=outline[(i+1)%outline.length],length=start.distanceTo(end)*scale;
        if(length<.72&&random()<.68)continue;
        const bolts=Math.max(1,Math.ceil(length/(1.32+random()*.55)));
        for(let j=0;j<bolts;j++){
          const q=start.clone().lerp(end,(j+.37+random()*.24)/bolts).multiplyScalar(.94);
          const n=faceNormal(q),p=fitted(q,1).addScaledVector(n,.032);
          const r=.092+.035*random();
          c.b.add(kit.petal,random()<.65?0x4b4240:0x89776c,p.x,p.y,p.z,r,r,r);
        }
      }
      if(underlay)return;

      // Old repairs occasionally bridge the edge of a thicker first patch. The
      // upper piece bends down to the shell where the lower piece stops.
      if(random()<.64){
        const corner=contour[(tornSide+2)%contour.length].clone().multiplyScalar(.78);
        const offset=new THREE.Vector2(corner.x*cos-corner.y*sin,corner.x*sin+corner.y*cos);
        const seatAt=(u,w)=>{
          const q=new THREE.Vector2(u*cos+w*sin,-u*sin+w*cos);
          let inside=false,distance=Infinity;
          for(const [i,start] of outline.entries()){
            const end=outline[(i+1)%outline.length],line=end.clone().sub(start),delta=q.clone().sub(start);
            const t=THREE.MathUtils.clamp(delta.dot(line)/line.lengthSq(),0,1);
            distance=Math.min(distance,delta.addScaledVector(line,-t).length());
            if((start.y>q.y)!==(end.y>q.y)&&q.x<start.x+(end.x-start.x)*(q.y-start.y)/(end.y-start.y))inside=!inside;
          }
          const support=inside?1:1-smooth(distance,0,.10);
          return support*(.03+gauge+Math.max(0,plateHeight(q,u,w)));
        };
        layPatch(a,e,width*(.39+.17*random()),height*(.37+.19*random()),roll+.37+random()*.58,{offset,seatAt});
      }
    }
    for(const [a,e,width,height,roll] of repairs)layPatch(a,e,width,height,roll);
    const geo=new THREE.BufferGeometry();
    for(const [key,array] of [["position",positions],["normal",normals],["color",colors]])geo.setAttribute(key,new THREE.Float32BufferAttribute(array,3));
    geo.setAttribute("mineralSkin",new THREE.Float32BufferAttribute(mineralSkin,1));
    geo.setAttribute("forgeContact",new THREE.Float32BufferAttribute(contactLight,1));
    geo.setIndex(indices);geo.computeBoundingSphere();
    const shell=mesh(parent,geo,new THREE.MeshStandardMaterial(),name);
    shell.userData.stockSeed=seed;
    finishSurface(s,shell,true);
  }

  // Repair locations are grouped near a shoulder, an old stove opening and the
  // underside. A change of hull part changes their scale, direction and coverage.
  function shellRepairs(seed){
    const yaw=seed*2.19;
    return [
      [yaw+.16,.49,.90,.63,-.38+Math.sin(seed)*.55],
      [yaw+.59,.33,.36,.67,.85],
      [yaw+1.62,-.46,.79,.40,-.61],
      [yaw+3.40,.75,.53,.68,1.05],
      [yaw+3.73,.60,.32,.33,-.71],
      [yaw+4.31,-.23,.79,.71,.33],
      [yaw+5.78,-.76,.47,.32,-.54]
    ];
  }

  function armoredBulb(s,c,kit,body,contacts){
    const {x,y,z,rx,ry,rz,palette,seed}=body;
    const shades=palette.map(linear);
    function skin(a,e){
      const oldAngle=Math.PI-a,ce=Math.cos(e),se=Math.sin(e);
      const bulge=1+.062*Math.sin(oldAngle*3+.63+seed)*ce+.035*Math.sin(oldAngle*5+e*4+seed);
      return v(x+ce*Math.sin(a)*rx*bulge+se*.95,y+se*ry,z+ce*Math.cos(a)*rz*bulge);
    }
    const tint=(a,e)=>shades[0].clone().lerp(shades[2],.47+.29*Math.sin(2*a+seed)*Math.cos(e)).multiplyScalar(.78+.13*Math.sin(e*2-seed));
    forgedShell(s,s.root,c,kit,{name:"rivetedBoilerArmor",seed,scale:Math.min(rx,ry,rz),skin,tint,repairs:shellRepairs(seed),contacts});
  }
  function duct(c,kit,points,radius,col, collars=true){
    const path=new THREE.CatmullRomCurve3(points);
    const tube=new THREE.TubeGeometry(path,Math.max(12,points.length*6),radius,10,false).toNonIndexed();
    c.b.add(tube,col,0,0,0,1,1,1);tube.dispose();
    if(collars)for(const k of [.035,.20,.40,.66,.91,.97]){
      const p=path.getPointAt(k),dir=path.getTangentAt(k).multiplyScalar(Math.min(.24,radius*.35));
      c.rod(p.clone().sub(dir),p.clone().add(dir),radius*2.20,k>.92?copper:0x927f67,true);
    }
  }
  function porthole(c,kit,p,d,diam,glass){
    const {b,rod}=c;
    const at=t=>p.clone().addScaledVector(d,t);
    rod(at(-.46),at(.21),diam*1.12,soot,true);
    rod(at(.20),at(.34),diam*1.03,0x695345,true);
    rod(at(.34),at(.43),diam*.9,0x878574,true);
    rod(at(.422),at(.448),diam*.77,0x343b39,true);
    rod(at(.448),at(.46),diam*.55,glass,true);
    const u=v(d.z,0,-d.x);
    for(let i=0;i<8;i++){
      const a=i*tau/8,pt=at(.465).addScaledVector(u,diam*.442*Math.cos(a));pt.y+=diam*.442*Math.sin(a);
      b.add(kit.petal,0x695f50,pt.x,pt.y,pt.z,.043*diam,.040*diam,.047*diam);
    }
    if(glass!==0x252728){
      const spot=at(.475).addScaledVector(u,diam*.12);spot.y+=diam*.093;
      b.add("blob",0xe4d2a8,spot.x,spot.y,spot.z,diam*.083,diam*.076,diam*.081);
    }
  }
  function garden(c,kit,s,x,y,z,w,d,flowers){
    const {b,cyl,rod}=c;
    b.box(0x81523b,x,y+.19,z,w,.38,d);
    b.box(0xad8059,x,y+.397,z,w+.11,.082,d+.11);
    b.box(0x463c35,x,y+.452,z,w-.15,.058,d-.18);
    const foliage=[0x46664a,0x637e4c,0x809c56,0xa5a46b];
    const count=Math.ceil(w*d*4.1);
    for(let i=0;i<count;i++){
      const px=x+(s.r()-.5)*(w-.23),pz=z+(s.r()-.5)*(d-.24),height=.22+s.r()*.22;
      b.add("blob",foliage[i%4],px,y+.48+height*.51,pz,.20+s.r()*.16,height,.20+s.r()*.15,0,s.r()*tau,0);
      if(i%3!==0){
        const px2=px+(s.r()-.5)*.08,h=y+.63+height*1.2;
        cyl(0x526947,px2,h-.095,pz,.021,.23);
        for(let k=0;k<3;k++){
          const a=k*tau/3;
          b.add(kit.petal,flowers[(k+i)%flowers.length],px2+Math.cos(a)*.065,h,pz+Math.sin(a)*.065,.085,.045,.085);
        }
      }
    }
    for(let k=0;k<Math.min(4,Math.floor(w));k++){
      const a=x+(k+.5)/Math.min(4,Math.floor(w))*w-w*.5;
      const edge=z+d*.49;
      rod(v(a,y+.41,edge),v(a+.14,y-.56,edge+.22),.026,0x5b6649,true);
      for(let j=0;j<5;j++){
        const px=a+Math.sin(k+j)*.112,py=y+.4-j*.19,pz=edge+.13+j*.042;
        b.add("blob",foliage[(j+k)%4],px,py,pz,.15,.11,.09,0,0,j%2?.64:-.68);
      }
    }
  }
  function doors(c,kit,x,y,z,angle,w,h,paint){
    const {b}=c;
    const a=f=>[x+Math.sin(angle)*f,z+Math.cos(angle)*f];
    const [xa,za]=a(.035),[xb,zb]=a(.14),[xd,zd]=a(.17);
    b.add(kit.arch,0x332925,xa,y+h*.5,za,w*1.17,h*1.07,.23,0,angle,0);
    b.add(kit.arch,paint,xb,y+h*.48,zb,w,h*.96,.125,0,angle,0);
    for(const offset of [-.29,-.12,.06,.25]){
      b.box(0x705549,xd+Math.cos(angle)*offset*w,y+h*.44,zd-Math.sin(angle)*offset*w,.027,h*.79,.083,0,angle,0);
    }
    b.box(0x4a3b32,xd,y+h*.24,zd,w*.82,.079,.094,0,angle,0);
    b.add("blob",0xc9a162,xd+Math.cos(angle)*w*.29,y+h*.43,zd-Math.sin(angle)*w*.29,.102,.101,.103);
    b.box(0xb3a08e,x,y+.041,z,w*1.16,.09,.41,0,angle,0);
  }
  function cottage(s,kit,opts,shells){
    const {x,y,z,w,d,h,tilt=0,turn=0,roof=0x895047,wall=0xb8ad90,door=0x657c69,awning=false,chase=0}=opts;
    const g=new THREE.Group();g.name="suspendedCastleHouse";g.position.set(x,y,z);g.rotation.set(tilt*.55,turn,tilt,"YXZ");s.root.add(g);
    const c=builder(kit),{b,rod,cyl}=c;
    const out=v(Math.sin(turn),0,Math.cos(turn));
    let hit=outerSkin(shells,v(x,y+h*.53,z),out);
    if(!hit){
      // A high dormer can clear the cap at sill level. Seat it farther down the slope.
      for(const offset of [-.4,-1.2,-2.2]){
        hit=outerSkin(shells,v(x,y+h*offset,z),out);
        if(hit){g.position.y=hit.point.y-h*.36;break;}
      }
    }
    if(hit){
      g.position.x=hit.point.x+out.x*d*.05;
      g.position.z=hit.point.z+out.z*d*.05;
    }
    // The shed roof runs back into the vessel; the inhabited bay exposes one eave.
    const style=Math.abs(Math.round((x+z)*7))%5;
    const depth=d*.87,back=d*.5-depth,frontZ=d*.50,high=h+(style===3?.22:.55)+w*(style===1?.17:.10),low=h+.18;
    b.box(wall,0,h*.50,(back+frontZ)*.5,w,h,depth);
    // The plaster cheek meets the high flashing under the tiles, closing the wedge at both ends.
    const cheek=new THREE.Shape();
    cheek.moveTo(back-.20,h-.12);cheek.lineTo(frontZ,h-.12);cheek.lineTo(frontZ,low);
    cheek.lineTo(back-.20,high-.05);cheek.closePath();
    const wedge=new THREE.ExtrudeGeometry(cheek,{depth:w,bevelEnabled:false});
    wedge.rotateY(-Math.PI/2);wedge.translate(w*.5,0,0);
    b.add(wedge,wall,0,0,0,1,1,1);wedge.dispose();
    const lanes=5+Math.floor(w*.9);
    for(let j=0;j<lanes;j++){
      const px=w*((j+.5)/lanes-.5);
      const broken=(style===0||style===3)&&j>lanes*.57;
      const eave=frontZ+(broken?.02:.38)+.10*Math.sin(j*1.78+x);
      const len=eave-back+.60,pitch=Math.atan2(high-low,len);
      b.box(broken?0x65554c:roof,px,(low+high)*.5,(back-.60+eave)*.5,w/lanes+.054,.16,Math.hypot(len,high-low),pitch,0,.025*Math.sin(j+turn));
    }
    for(const side of [-1,1]){
      b.box(wood,side*(w*.5-.12),h*.49,frontZ+.035,.16,h,.16);
      rod(v(side*w*.47,.12,frontZ+.06),v(side*w*.17,h-.1,frontZ+.06),.12,wood);
      rod(v(side*w*.47,h-.42,frontZ-.36),v(side*w*.47,low-.10,frontZ+.39),.12,wood);
    }
    const front=d*.5;
    doors(c,kit,-w*.26,.03,front+.048,0,Math.min(1.12,w*.22),h*.64,door);
    b.box(0x5f483a,-w*.25,.02,front+.44,w*.43,.23,.81);
    windowAt(b,kit,w*.23,h*.51,front+.058,Math.min(1.27,w*.27),h*.43,0);
    b.box(wood,w*.25,h*.26,front+.25,w*.38,.27,.40);
    for(let k=0;k<5;k++)b.add("blob",k%2?0x87935e:0x4d7150,w*.14+k*w*.052,h*.31,front+.29,.112,.12,.125);
    for(const side of [-1,1]){
      const px=w*.32*side;
      rod(v(px,-.025,front-.24),v(px,-1.21,front-.68),.13,0x5a453b);
      b.box(0x765844,px,.04,front+.27,.12,.16,.80);
    }
    if(style===1||style===4){
      // A lean-to over a boarded workshop. One board has slipped below the sill.
      const sign=x<0?-1:1,side=sign*(w*.50+.48);
      b.box(wall,side,h*.32,.14,1.16,h*.64,d*.77);
      b.box(roof,side,h*.72,.14,1.68,.16,d*.90,0,0,-sign*.32);
      for(let j=0;j<6;j++)b.box(wood,side+sign*.60,h*.38+(j===2?-.18:0),-.32*d+j*d*.128,.13,h*.60,d*.11,0,.03,sign*.04);
    }else if(style===2){
      const bay=w*.21;
      b.box(wood,bay,h*.51,front+.47,w*.43,h*.48,.88);
      windowAt(b,kit,bay,h*.53,front+.93,w*.31,h*.38,0);
      b.box(roof,bay,h*.80,front+.55,w*.53,.17,1.3,.21);
    }else if(style===3){
      const face=-w*.26;
      for(let j=0;j<3;j++)b.box(wood,face,h*(.48+j*.09),front+.23,w*.30,.17,.14,0,0,.10+j*.045);
    }
    if(chase>0){
      const px=w*.30,pz=-d*.24;
      cyl(0x654c43,px,h+chase*.6,pz,.49,chase*1.48);
      cyl(soot,px,h+chase*1.31,pz,.60,.15);
    }
    if(awning){
      for(let i=0;i<8;i++){
        const left=(i-4)*w*.119,right=left+w*.119,positions=[],col=i%2?0x975047:0xcab994;
        function sail(px,u){
          return v(px,h*.83-.27*u-.16*Math.sin(Math.PI*u)-.09*(1-Math.abs(px/(w*.5))),front+.04+1.21*u);
        }
        for(let j=0;j<4;j++){
          const a=sail(left,j/4),b=sail(right,j/4),d=sail(left,(j+1)/4),e=sail(right,(j+1)/4);
          for(const p of [a,d,b,b,d,e,d,a,b,d,b,e])positions.push(...p.toArray());
        }
        const hem=sail((left+right)*.5,1);hem.y-=.21;
        for(const p of [sail(left,1),hem,sail(right,1),sail(right,1),hem,sail(left,1)])positions.push(...p.toArray());
        const strip=new THREE.BufferGeometry();strip.setAttribute("position",new THREE.Float32BufferAttribute(positions,3));strip.computeVertexNormals();
        b.add(strip,col,0,0,0,1,1,1);strip.dispose();
      }
      for(const side of [-1,1])rod(v(side*w*.47,h*.82,front+.06),v(side*w*.47,h*.73,front+.95),.056,wood);
    }
    const model=b.finish(g,"roofTimberDoorsAndWindows");finishSurface(s,model,false,{wall,roof,door,seed:Math.round(s.r()*4)/4});
    if(style===1||style===3){
      const walk=builder(kit),width=w*.92;
      for(let j=0;j<8;j++){
        const len=1.01+.26*Math.cos(j*3.7+turn);
        walk.b.box(j%3?wood:0x8a745e,(j-3.5)*width/8,-.08,frontZ+len*.43,width/8-.028,.14,len,.025*Math.sin(j),0,0);
      }
      for(const side of [-1,1]){
        walk.rod(v(side*w*.38,-.10,frontZ+.82),v(side*w*.38,-1.31,frontZ-.77),.15,iron);
        walk.rod(v(side*w*.43,-.04,frontZ+.85),v(side*w*.43,.85,frontZ+.81),.09,wood);
      }
      walk.rod(v(-w*.43,.82,frontZ+.81),v(w*.18,.65,frontZ+.83),.068,wood);
      garden(walk,kit,s,-w*.15,-.02,frontZ+.53,w*.39,.56,[0xa17869,0xc8b998,0xa89977]);
      finishSurface(s,walk.b.finish(g,"windowHerbsAndServiceWalk"));
    }
    model.castShadow=true;
  }
  function rail(c,kit,a,b,h,woodTop=false){
    const length=a.distanceTo(b),count=Math.max(2,Math.ceil(length/.94));
    for(let i=0;i<=count;i++){
      const p=a.clone().lerp(b,i/count),top=v(p.x,p.y+h,p.z);
      c.rod(p,top,i%3? .059:.107,iron);
      if(i%3===0)c.b.add(kit.petal,brass,top.x,top.y+.035,top.z,.105,.10,.105);
    }
    for(const k of [.29,1]){
      const aa=v(a.x,a.y+h*k,a.z),bb=v(b.x,b.y+h*k,b.z);
      c.rod(aa,bb,k===1?.093:.047,k===1&&woodTop?0x967359:patina,k===1);
    }
  }
  function salvageFence(c,kit,a,b){
    const length=a.distanceTo(b),dir=b.clone().sub(a).normalize(),yaw=Math.atan2(dir.x,dir.z);
    const side=v(dir.z,0,-dir.x),count=Math.ceil(length/2.65),posts=[];
    const seed=Math.round(a.x*3.1+a.z*1.9);
    for(let i=0;i<=count;i++){
      const u=i===0||i===count?i/count:(i+.20*Math.sin(i*7.3+seed))/count;
      const base=a.clone().lerp(b,u),h=.91+.24*Math.sin(seed+i*2.47);
      const head=base.clone().addScaledVector(side,.12*Math.sin(i*2.16)).add(v(0,h,0));
      c.rod(base.clone().add(v(0,-.14,0)),head,i%3?.14:.093,i%3?0x77614d:0x575051,i%3===0);
      posts.push(head);
    }
    const link=new THREE.TorusGeometry(1,.18,4,8).toNonIndexed();
    for(let i=1;i<posts.length;i++){
      const a=posts[i-1],b=posts[i],mode=wrap(i+seed,5);
      const point=u=>a.clone().lerp(b,u).add(v(0,-(.06+(mode<2?.25:.08))*Math.sin(u*Math.PI),0));
      if(mode===0){
        const links=Math.ceil(a.distanceTo(b)/.105);
        for(let j=0;j<links;j++){
          const p=point((j+.5)/links);
          c.b.add(link,j%7<3?0x785538:0x575454,p.x,p.y,p.z,.037,.075,.050,Math.PI*.5,yaw,j%2?.92:.14);
        }
      }else if(mode===1||mode===4){
        for(let j=0;j<9;j++)c.rod(point(j/9),point((j+1)/9),.045,0x857057,true);
      }else{
        const grain=mode===2?0x786454:0x897252;
        c.rod(a,b,.13,grain);
        const boards=mode===2?4:2;
        for(let j=0;j<boards;j++){
          const p=point((j+.27)/(boards+.24)),h=.58+.26*Math.sin(j*5.4+i);
          c.b.box(j%2?grain:0x665246,p.x,p.y-h*.38,p.z,.20+.12*Math.sin(j+i)**2,h,.10,0,yaw+Math.PI*.5,.09*Math.cos(j*3.8+i));
        }
      }
    }
    link.dispose();
  }
  function terrace(s,c,kit,{x,y,z,w,d,side,plants=true,door=false}){
    const {b,rod,cyl}=c;
    b.box(iron,x,y-.31,z,w+.12,.57,d+.09);
    for(let j=0;j<Math.ceil(d/.38);j++){
      b.box([0xa38763,0x80644e,0x8f7458,0xaf8a60][j%4],x,y-.021,z-d*.5+.19+j*.38,w,.075,.367);
    }
    const edge=x+w*.5*side,inner=x-w*.5*side;
    rail(c,kit,v(edge,y,z-d*.5),v(edge,y,z+d*.5),.86,true);
    for(const end of [-1,1])rail(c,kit,v(edge,y,z+end*d*.5),v(inner,y,z+end*d*.5),.86,true);
    for(const t of [-.36,0,.36]){
      const bz=z+d*t;
      rod(v(edge,y-.29,bz),v(inner-side*2.6,y-3.7,bz+.23),.245,wood);
      rod(v(edge-side*.44,y-.41,bz),v(inner-side*.23,y-2.6,bz),.132,copper,true);
    }
    if(plants){
      garden(c,kit,s,side<0?x-w*.22:x+w*.22,y,z-d*.25,w*.43,Math.min(1.2,d*.23),[0xe9ae59,0xe4c4b0,0xad7792]);
      garden(c,kit,s,x,y,z+d*.31,w*.46,Math.min(1.02,d*.24),[0xd3c4da,0xc98c89,0xf3cc68]);
      const strip=edge-side*.34,greens=[0x4e704a,0x698e4b,0x779d5e,0xa6a66a];
      const blooms=[0xb76b7c,0xd4959d,0xeac269,0xb3a3cb,0xedd8aa];
      b.box(0x714b37,strip,y+.22,z,.67,.44,d*.69);
      b.box(0x3b392e,strip,y+.455,z,.59,.053,d*.65);
      for(let j=0;j<11;j++){
        const pz=z+(j-5)*d*.059,high=.25+s.r()*.38;
        const px=strip+side*s.r()*.24;
        b.add("blob",greens[j%4],px,y+.52+high*.57,pz,.33,high,.40,0,s.r()*tau,.11);
        b.add("blob",greens[(j+1)%4],px-side*.18,y+.83+high*.46,pz+.18,.18,.27,.20);
        for(let f=0;f<3;f++)b.add(kit.petal,blooms[(j+f)%5],px+side*(f-.95)*.15,y+.65+high+s.r()*.21,pz+s.r()*.31-.15,.095,.082,.093);
      }
      for(let j=0;j<5;j++){
        const pz=z+(j-2)*d*.12,drop=.91+s.r()*.82;
        const path=[v(edge-side*.15,y+.57,pz),v(edge+side*.13,y+.20,pz+.08),v(edge+side*.25,y-drop*.48,pz+.12),v(edge+side*.52,y-drop,pz-.11)];
        for(let part=1;part<path.length;part++){
          rod(path[part-1],path[part],.029,0x526341,true);
          for(let i=0;i<3;i++){
            const leaf=path[part-1].clone().lerp(path[part],i/3);
            leaf.z+=(i%2?1:-1)*.142;
            b.add("blob",greens[(i+j+part)%4],leaf.x,leaf.y,leaf.z,.16,.135,.21,0,i*.72,(i%2?1:-1)*.56);
          }
        }
      }
      cyl(wood,x,y+.53,z+.28,1.15,.075);cyl(iron,x,y+.24,z+.28,.10,.55);
      for(const sign of [-1,1]){
        b.box(patina,x+sign*.81,y+.29,z+.28,.46,.11,.49);
        for(const zz of [-.17,.17])b.box(wood,x+sign*.81,y+.13,z+.28+zz,.055,.27,.054);
      }
    }
    if(door){
      b.box(0x9f9688,inner-side*.24,y+1.10,z,1.10,2.36,2.55);
      doors(c,kit,inner+side*.35,y,z,side*Math.PI/2,1.26,2.08,0x6f7367);
    }
  }
  function stair(c,kit,a,b,width){
    const n=Math.max(5,Math.ceil(Math.abs(b.y-a.y)/.28));
    const flat=v(b.x-a.x,0,b.z-a.z),theta=Math.atan2(flat.x,flat.z);
    const step=flat.length()/n,side=v(Math.cos(theta),0,-Math.sin(theta));
    for(let j=0;j<n;j++){
      const p=a.clone().lerp(b,(j+.5)/n);
      c.b.box(j%2?0x8c7256:0x98795d,p.x,p.y-.05,p.z,width,.108,step+.022,0,theta,0);
    }
    for(const sign of [-1,1]){
      const offset=side.clone().multiplyScalar(sign*width*.44);
      rail(c,kit,a.clone().add(offset),b.clone().add(offset),.68,true);
      const under=v(0,-.23,0);
      c.rod(a.clone().add(offset).add(under),b.clone().add(offset).add(under),.18,iron);
    }
  }
  // A rolled pressure vessel has a flared shoulder, a pinched waist, and a separately forged cap.
  // Ring coordinates follow the local centreline so a canted tower still joins its neighbours.
  function pressureTower(s,kit,spec,neighbours){
    const [x,y,z,rx,rz,height,lean,variant,pitch,roll]=spec;
    const pivot=new THREE.Group();pivot.position.set(x,y,z);pivot.name="castlePressureTurret";pivot.rotation.set(pitch,0,roll,"ZXY");s.root.add(pivot);
    const rings=[[0,.67],[.07,.80],[.14,.88],[.23,.81],[.36,.76],[.51,.84],[.55,.97],[.59,1.02],[.63,1.01],[.66,.94],[.76,.93],[.85,.83],[.93,.63],[.98,.36],[1,.045]];
    const c=builder(kit);
    const [base,top]=[
      [0x544d4b,0x898381],[0x484348,0x787579],[0x584e4c,0x878485],
      [0x544e52,0x938e8b],[0x48464a,0x817e80],[0x574a46,0x817c7a]
    ][variant];
    const tin=linear(base),cap=linear(top),cement=linear(variant%2?0xa8a19d:0xb2aaa5);
    const inverse=pivot.quaternion.clone().invert();
    const contacts=neighbours.filter(other=>other!==spec).map(([nx,ny,nz,rx,rz,h,l,,ax,az])=>{
      const centre=v(l*.5,h*.52,l*.08).applyEuler(new THREE.Euler(ax,0,az,"ZXY"))
        .add(v(nx-x,ny-y,nz-z)).applyQuaternion(inverse);
      return {x:centre.x,y:centre.y,z:centre.z,rx:rx*.91,ry:h*.43,rz:rz*.91};
    });
    function slope(index){
      if(index===0||index===rings.length-1)return 0;
      const [x,y]=rings[index], [lo,a]=rings[index-1], [hi,b]=rings[index+1];
      const left=(y-a)/(x-lo),right=(b-y)/(hi-x);
      return left*right<=0?0:2*left*right/(left+right);
    }
    const slopes=rings.map((_,index)=>slope(index));
    function radiusAt(h){
      let i=1;while(i<rings.length-1&&rings[i][0]<h)i++;
      const [lo,a]=rings[i-1],[hi,b]=rings[i];
      const t=(h-lo)/(hi-lo),ease=t*t*(3-2*t);
      const base=a*(1-ease)+b*ease+(hi-lo)*t*(1-t)*((1-t)*slopes[i-1]-t*slopes[i]);
      const waist=[.01,-.19,.11,-.065,.15,-.17][variant];
      const flange=[-.042,-.12,.02,-.055,-.102,-.06][variant];
      return base+waist*Math.sin(h*Math.PI)**2+flange*(1-smooth(h,.08,.43))
        +.045*Math.sin(h*8+variant)*Math.sin(h*Math.PI);
    }
    function skin(h,a,offset=0){
      const wobble=1+.035*Math.sin(3*a+variant+h*3)+.018*Math.cos(5*a-4*h+variant);
      const radius=radiusAt(h)*wobble;
      return v(h*lean+(rx*radius+offset)*Math.sin(a),height*h+.22*Math.sin(2*a+variant)*Math.sin(h*Math.PI),.15*lean*h+(rz*radius+offset)*Math.cos(a));
    }
    const repairs=[
      [3.24,.72,.49,.45,-.63],[4.59,.94,.63,.55,.51],[2.27,.41,.55,.76,1.12],
      [.36,-.40,.68,.46,-.72],[5.56,-.15,.36,.51,.64],[1.27,.22,.80,.38,-.19],
      [4.05,-.39,.42,.57,-.40],[2.88,.88,.30,.53,-.71],[3.58,.38,.31,.65,.21],
      [.94,.73,.53,.28,.49],[5.47,.52,.32,.48,-.65]
    ].map(([a,e,w,h,r],i)=>[a+variant*.67,e+Math.sin(i+variant)*.14,w,h,r+.21*variant]);
    forgedShell(s,pivot,c,kit,{
      name:"turretShell",seed:18+variant*.83,scale:Math.min(rx,rz),repairs,contacts,
      skin:(a,e)=>skin(.5+.5*Math.sin(e),a),
      tint:(a,e)=>{
        const shoulder=e+.049*Math.sin(a*3+variant)+.033*Math.cos(a*7);
        const seam=smooth(shoulder,.04,.21)*(1-smooth(shoulder,.32,.55));
        return tin.clone().lerp(cap,smooth(e,.17,.76)).lerp(cement,seam*.84)
          .multiplyScalar(.77+.15*Math.sin(a*2+variant+e)*Math.cos(e)+.075*Math.cos(a*3-3*e));
      }
    });
    for(const [a,h,d] of (variant===1||variant===4?[[Math.PI+.38,.75,rx*.25]]:[[Math.PI+.26,.79,rx*.27],[Math.PI-.34,.765,rx*.24]])){
      const yaw=a+[.0,.55,-.68,-.48,1.05,-1.3][variant];
      const p=skin(h,yaw,-.13),direction=v(Math.sin(yaw),.08,Math.cos(yaw)).normalize();
      const end=p.clone().addScaledVector(direction,d*(variant===0?.28:.18));
      c.rod(p,end,d*1.02,0x655b50,true);porthole(c,kit,end,direction,d,0x252728);
    }
    // A chain of U-shaped repair staples follows the curved shell with both ends bolted into the plate.
    for(let j=0;j<Math.floor(height*.58);j++){
      const h=.10+j*.8/height,a=3.94+.11*Math.sin(h*6+variant);
      const left=skin(h,a-.54/rx,.01),right=skin(h,a+.54/rx,.01);
      const outward=v(Math.sin(a)*.30,-.075,Math.cos(a)*.30);
      const l=left.clone().add(outward),r=right.clone().add(outward);
      c.rod(left,l,.075,iron,true);c.rod(l,r,.085,0x574e43,true);c.rod(r,right,.075,iron,true);
      for(const p of [left,right])c.b.add("blob",0x968574,p.x,p.y,p.z,.13,.13,.13);
    }
    // Staggered yokes carry the tilted vessel back toward the inner frame.
    if(variant!==2){
      const inward=Math.atan2(-x,4-z);
      for(const [offset,level] of [[-.89,.19],[1.08,.26]]){
        const a=inward+offset,outer=v(Math.sin(a),0,Math.cos(a));
        const shoe=skin(level,a,.24),head=shoe.clone().addScaledVector(outer,.42);
        const anchor=v(-x*.47+outer.x*1.3,-3.6,(4-z)*.42+outer.z*1.3);
        c.rod(shoe.clone().addScaledVector(outer,-.42),head,1.48,0x393b3c,true);
        c.rod(head,anchor,.65,0x4c5054,true);
        c.rod(head.clone().add(v(0,-1.65,0)),anchor,.33,0x55524b);
        c.b.add("blob",0x766b60,head.x,head.y,head.z,.33,.36,.34);
      }
    }
    const details=c.b.finish(pivot,"turretBrowsPortsAndLadder");finishSurface(s,details);
    // The yoke fixes this tilted rest pose to the upper frame.
    return pivot;
  }

  function upperWorks(s,kit){
    // Staggered fore and aft centres keep the roof unobstructed and the skyline off balance.
    const towers=[
      [-.4,-39.8,4.8,17.9,18.6,34.0,.8,2,-.045,-.092],
      [-10.5,-34.6,-7.2,13.6,15.0,32.3,-.7,0,.11,.196],
      [10.4,-40.8,-16.2,11.9,12.2,28.5,1.5,3,-.101,-.198],
      [-17.0,-41,-9.2,9.5,9.2,22.4,-.9,1,.10,.227],
      [12.8,-36,13.3,11.3,12.7,26.9,1.0,4,-.09,-.19],
      [-12.7,-31.3,17.9,9.7,8.7,25.8,-.8,5,.152,.166]
    ];
    const upperStart=s.root.children.length;
    const skins=towers.map(spec=>pressureTower(s,kit,spec,towers).getObjectByName("turretShell"));
    s.root.updateMatrixWorld(true);
    // A visible girder crosses each of the larger gaps in front of the inner frame.
    const bracing=builder(kit);
    for(const [shoe,elbow,heel,side] of [
      [v(-21.5,-36.7,-15.5),v(-20.3,-44,-14.4),v(-12.1,-53.4,-13.6),-1],
      [v(15.3,-35.5,-23.5),v(15.6,-41.3,-20.6),v(10.3,-49.5,-15.9),1],
      [v(-13.1,-32.7,22.5),v(-15.9,-43.1,21.4),v(-9.3,-51.4,17.2),-1],
      [v(18.1,-31.8,15.5),v(20.2,-39.5,13.3),v(12.5,-50.0,12.7),1]
    ]){
      const offset=v(side*.98,-.18,1.3);
      bracing.rod(shoe,elbow,1.04,0x555655);
      bracing.rod(elbow,heel,1.16,0x44494f);
      bracing.rod(shoe.clone().add(offset),heel.clone().add(offset),.47,0x4d5050,true);
      bracing.rod(elbow,shoe.clone().add(offset),.32,0x554945);
      bracing.rod(elbow,heel.clone().add(offset),.38,0x554c47);
      for(const [point,r] of [[shoe,.96],[elbow,1.11],[heel,1.23]]){
        const axis=v(0,-.32,.72);
        bracing.rod(point.clone().sub(axis),point.clone().add(axis),r*1.48,0x3d4246,true);
        bracing.b.add("blob",0x74665a,point.x,point.y-.34,point.z-.77,r*.40,r*.32,r*.21);
      }
    }
    finishSurface(s,bracing.b.finish(s.root,"castleTurretLoadBraces"));
    // Brick drum seated into the shoulder under the playing surface, with a projecting
    // wheelhouse, an off-centre watch cupola and timber braces under the eaves.
    const crown=builder(kit),wall=0xbaa986,tile=0x865246;
    crown.cyl(wall,0,-4.9,6,19.3,7.9,28.5);
    crown.cyl(0x5e574b,0,-1.14,6,19.7,.45,28.9);
    for(let i=0;i<16;i++){
      const a=i*tau/16,x=Math.sin(a)*9.58,z=6+Math.cos(a)*14.1,dir=v(Math.sin(a),0,Math.cos(a));
      if(i%3!==1)windowAt(crown.b,kit,x,-3.45,z,1.14,2.35,a);
      crown.rod(v(x,-1.4,z),v(x-dir.x*1.2,-5.42,z-dir.z*1.2),.25,wood);
    }
    const crowning=crown.b.finish(s.root,"underDeckMasonryAndLookout");finishSurface(s,crowning,false,{roof:tile,wall,door:wood,seed:.50});
    const lantern=builder(kit),lx=-11.5,lz=11.4;
    lantern.cyl(0x78725f,lx,-1.51,lz,3.16,5.12,3.19);
    lantern.cyl(0x736452,lx,1.02,lz,3.65,.34,3.68);
    lantern.cyl(0x536569,lx,2.44,lz,2.84,2.65,2.84);
    for(let j=0;j<8;j++){
      const a=j*tau/8,p=v(lx+1.45*Math.sin(a),2.44,lz+1.45*Math.cos(a));
      lantern.b.box(0xa69c73,p.x,p.y,p.z,.78,1.48,.16,0,a,0);
      lantern.b.box(0x4b534e,p.x+.09*Math.sin(a),p.y,p.z+.09*Math.cos(a),.58,1.19,.05,0,a,0);
    }
    lantern.b.add(kit.cone,0x756457,lx,4.49,lz,4.25,1.71,4.25,0,0,.13);
    lantern.rod(v(lx,5.15,lz),v(lx-.27,6.86,lz+.12),.08,iron,true);
    finishSurface(s,lantern.b.finish(s.root,"octagonalWatchLantern"));
    // Long lattice arms break the silhouette. Uneven tension wires return to the barrel shoulder.
    const crane=builder(kit);
    for(const side of [-1,1]){
      const a=v(side*15,-15.5,9),b=v(side*(side<0?25:22),-9,13),brace=v(a.x,-18.8,a.z);
      crane.rod(a,b,.17,iron,true);crane.rod(brace,b,.19,iron,true);
      for(let i=0;i<7;i++){
        const u=i/7,d=(i+1)/7;
        crane.rod(a.clone().lerp(b,u),brace.clone().lerp(b,d),.085,iron,true);
        crane.rod(brace.clone().lerp(b,d),a.clone().lerp(b,d),.064,copper,true);
      }
      crane.rod(b,v(side*10.4,-3,10),.046,iron,true);
      crane.cyl(0x766855,b.x,b.y-.46,b.z,.6,.85,.51);
    }

    // Short, bent flues sit outside the shell. The roofline stays clear of their cowls.
    for(const [points,radius,color] of [
      [[v(-15.8,-22,-11.2),v(-18.6,-20,-12.8),v(-19.8,-15.4,-13.6),v(-19.1,-10.6,-14.3)],.75,0x52616a],
      [[v(-19.2,-30.5,-15.5),v(-22,-28.0,-16.8),v(-23.8,-25.2,-18.1),v(-24.5,-22.1,-18.1)],.63,0x6b5246],
      [[v(15.2,-17.5,14.8),v(18.2,-15.2,17.1),v(19.1,-9.2,17.8),v(20.6,-5.4,18.2)],.83,0x575653]
    ]){
      duct(crane,kit,points,radius,color,false);
      const foot=points[0],bend=points[1],mouth=points.at(-1);
      crane.rod(foot,foot.clone().lerp(bend,.20),radius*2.45,soot,true);
      const stem=mouth.clone().sub(points.at(-2)).normalize();
      crane.rod(mouth.clone().addScaledVector(stem,-.46),mouth,radius*2.28,0x766759,true);
      crane.rod(mouth.clone().addScaledVector(stem,.16),mouth.clone().addScaledVector(stem,.40),radius*2.52,iron,true);
      for(const side of [-1,1]){
        const a=mouth.clone().add(v(side*radius*.74,-.12,0));
        crane.rod(a,a.clone().addScaledVector(stem,.36),.16,iron,true);
      }
    }
    // The cantilevered lookout sits on diagonal corbels off the shoulder.
    const gx=-21.6,gy=-22.2,gz=-11.8;
    crane.b.box(wood,gx,gy,gz,6.6,.42,4.8,0,-.22,.05);
    crane.b.box(iron,gx,gy-.32,gz,6.9,.26,5.1,0,-.22,.05);
    for(const oz of [-2.1,2.1]){
      crane.rod(v(gx-2.4,gy-.3,gz+oz),v(-13.8,gy-6.8,gz+oz*.7),.34,iron);
      crane.rod(v(gx+1.8,gy-.3,gz+oz),v(-14.2,gy-5.4,gz+oz*.7),.28,iron);
      crane.rod(v(gx-2.8,gy+.1,gz+oz),v(gx-2.8,gy+2.2,gz+oz),.14,iron);
      crane.rod(v(gx+2.2,gy+.1,gz+oz),v(gx+2.2,gy+2.2,gz+oz),.14,iron);
    }
    crane.rod(v(gx-2.8,gy+2.1,gz-2.1),v(gx-2.8,gy+2.1,gz+2.1),.13,wood);
    crane.rod(v(gx-2.8,gy+2.1,gz-2.1),v(gx+2.2,gy+2.1,gz-2.1),.13,wood);
    crane.rod(v(gx-2.8,gy+2.1,gz+2.1),v(gx+2.2,gy+2.1,gz+2.1),.13,wood);
    // Overhead iron crane-jib + hanging signal lantern on the gantry corner.
    crane.rod(v(gx-2.6,gy+2.1,gz-2.0),v(gx-4.8,gy+4.8,gz-3.2),.15,iron,true);
    crane.rod(v(gx-4.8,gy+4.8,gz-3.2),v(gx-4.8,gy+2.9,gz-3.2),.06,iron,true);
    crane.cyl(brass,gx-4.8,gy+2.4,gz-3.2,.48,.92,.48);
    // Elbows follow the shoulder into the drum instead of crossing it with straight rails.
    for(const [mx,mz] of [[-16.4,-8.2],[-13.5,-15.8],[14.8,11.4]]){
      const side=Math.sign(mx);
      duct(crane,kit,[v(mx,-16.5,mz),v(mx+side*1.1,-22,mz+.5),
        v(mx+side*1.3,-26.6,mz+1.4),v(mx-side*.6,-30.1,mz+2.7)],.33,0x55676f,false);
    }
    finishSurface(s,crane.b.finish(s.root,"riggingAndDerricks"));


    const joinery=builder(kit);
    const leanRoof=0x894f40,oldWall=0xb3a694;
    // A shallow curved service gallery links the inhabited rooms across the front waist.
    const curve=new THREE.CatmullRomCurve3([v(-17.0,-31.5,-11.9),v(-13.5,-30.8,-17.1),
      v(-5,-30.15,-19.5),v(1.9,-28.9,-22.4),v(6.6,-27.7,-22.1)]);
    for(let i=0;i<23;i++){
      const q=curve.getPointAt(i/23),next=curve.getPointAt((i+1)/23);
      const tangent=next.clone().sub(q),along=Math.atan2(-tangent.z,tangent.x);
      const mid=q.clone().lerp(next,.5),over=v(Math.sin(along)*.71,0,Math.cos(along)*.71);
      joinery.b.box(wood,mid.x,mid.y,mid.z,tangent.length()+.03,.24,1.55,0,along,0);
      if(i%2===0)joinery.rod(q.clone().sub(over),q.clone().sub(over).add(v(0,.9,0)),.067,iron,true);
      joinery.rod(q.clone().sub(over).add(v(0,.9,0)),next.clone().sub(over).add(v(0,.9,0)),.077,iron,true);
      if(i%4===0)joinery.rod(q.clone().sub(over),q.clone().add(over).add(v(0,-2.4,.4)),.18,wood);
    }
    for(const [x,y,z,w,h,turn] of [[-6.2,-30.7,-18.9,5.2,4.2,3.16],[-1.6,-29.7,-20.4,4.25,3.5,2.86]]){
      joinery.b.box(oldWall,x,y+h*.5,z,w,h,2.25,.025,turn,-.055);
      joinery.b.box(leanRoof,x,y+h+.14,z-.18,w+.43,.26,3.04,-.20,turn,-.055);
      for(const side of [-1,1])windowAt(joinery.b,kit,x+side*w*.22,y+h*.62,z-1.13,.91,1.35,Math.PI);
    }
    duct(joinery,kit,[v(-1.2,-15.3,-16),v(-2.4,-17.8,-19.2),v(-4.8,-20.3,-18.6),v(-4.4,-24,-17.9),v(-2,-25.3,-16)],.46,0x697c73);
    finishSurface(s,joinery.b.finish(s.root,"waistWorkshopAndCatwalk"),false,{wall:oldWall,roof:leanRoof,door:wood,seed:.75});
    const dwellings=[
      [-12,-5.2,5.7,5.9,8.2,4.3,-1.63,.08,0xaf7551,0xc3b29b],
      [9.6,-7.9,-9.7,5.1,6.8,4.7,2.70,-.11,0x694c40,0xc4b295],
      [-9.3,-13.9,-15.9,6.9,4.6,3.5,3.35,-.08,0xa05a40,0xb3a797],
      [11.4,-18.6,-15.9,6.1,4.1,3.1,2.86,.10,0x957047,0xc6b48e],
      [-15.5,-22.1,6.3,4.7,5.3,4.3,-1.48,-.11,0x665448,0xc2b49b],
      [17.2,-25.7,9.1,4.7,6.7,3.8,1.72,.12,0x964e40,0xb5aea0],
      [-17,-29.6,-12.5,5.5,3.9,3.9,-2.17,-.15,0xab6a42,0xb4a186],
      [2.3,-23.4,23.4,7.8,4.0,4.5,.12,.09,0x97654e,0xbfad8f]
    ];
    for(const [i,[x,y,z,w,d,h,turn,tilt,roof,wall]] of dwellings.entries())
      cottage(s,kit,{x,y,z,w,d,h,turn,tilt,roof,wall,awning:i===0||i===3||i===4,chase:i%3===2?1.3:0},skins);
    const c=builder(kit);
    for(const [x,y,z,k] of [[-17,-21.6,-7,-1],[-13,-11.3,11,-1],[15,-16.8,9,1]]){
      for(let j=0;j<2;j++){
        const a=v(x+k*j*.64,y,z),b=v(x+k*(2.8+j*.38),y-3,z+2);
        duct(c,kit,[a,b,v(b.x+.9*k,b.y-3.6,z+2.9),v(x-k*1.5,y-7.25,z+4)],j?.29:.52,j?0x6d806e:0x8a644c);
      }
    }
    const m=c.b.finish(s.root,"externalFeedAndReturnPipes");finishSurface(s,m);
    const parts=s.root.children.slice(upperStart),frame=new THREE.Group();
    frame.name="upperBearingFrame";s.root.add(frame);
    for(const part of parts)frame.add(part);
    frame.add(s.flues);s.upperFrame=frame;
    s.sprung.push({object:frame,rest:0,angle:0,velocity:0,phase:.81,stiffness:19});
  }

  function sternWing(s,kit,side){
    const joint=new THREE.Group();joint.name="castleSternWing";
    joint.position.set(side*15,-50-cradleY,18);s.engineCradle.add(joint);
    const c=builder(kit),pos=[],colors=[];
    const fingers=[v(0,1,0),v(side*9,7,5),v(side*16,12,12),v(side*15,1.4,15),v(side*12,-6,13),v(side*7,-11.3,9),v(side,-9,2)];
    const knuckle=v(side*4.2,1.2,2.5);
    for(let k=1;k<fingers.length-1;k++){
      const a=fingers[k],b=fingers[k+1],shade=linear([0x6c5350,0x91715a,0x715253,0x725749,0x8c6a56][k-1]);
      const point=(u,w)=>{
        const edge=a.clone().lerp(b,u),scallop=Math.sin(Math.PI*u);
        edge.lerp(knuckle,.17*scallop);
        const p=knuckle.clone().lerp(edge,w);p.z+=Math.sin(Math.PI*w)*scallop*2.1;return p;
      };
      for(let j=0;j<5;j++)for(let i=0;i<6;i++)
        for(const [xx,yy] of [[0,0],[1,0],[0,1],[1,0],[1,1],[0,1]]){
          const p=point((i+xx)/6,(j+yy)/5);pos.push(...p.toArray());colors.push(shade.r,shade.g,shade.b);
        }
      c.rod(knuckle,b,k===2?.35:.20,0x4d514b,true);
    }
    duct(c,kit,[v(0,-3,0),knuckle,fingers[1],fingers[2]],.35,0x97836a,false);
    const geo=new THREE.BufferGeometry();geo.setAttribute("position",new THREE.Float32BufferAttribute(pos,3));geo.setAttribute("color",new THREE.Float32BufferAttribute(colors,3));geo.computeVertexNormals();
    const m=mesh(joint,geo,new THREE.MeshLambertMaterial({side:THREE.DoubleSide}),"scallopedWingMembrane");finishSurface(s,m);
    finishSurface(s,c.b.finish(joint,"articulatedWingSpars"));
    s.sprung.push({object:joint,rest:0,angle:0,velocity:0,phase:side*2,stiffness:7.2});
  }

  function sternPropeller(s,kit){
    const mount=new THREE.Group();mount.position.y=-cradleY;s.engineCradle.add(mount);
    const c=builder(kit),joint=new THREE.Group();joint.name="castleTailPropeller";joint.position.set(2,-45,39);mount.add(joint);
    for(const x of [-4,4]){
      c.rod(v(x,-48,27),v(2,-45,38.8),.39,iron,true);
      c.rod(v(x,-42,26),v(2,-45,38.8),.28,copper,true);
    }
    finishSurface(s,c.b.finish(mount,"sternDriveTruss"));
    const rotor=builder(kit);
    rotor.cyl(0x826c54,0,0,0,1.8,2.2,1.8,Math.PI/2);
    for(let i=0;i<3;i++){
      const a=i*tau/3;
      rotor.b.add("sphere",0x664e3d,3.05*Math.cos(a),3.05*Math.sin(a),.14,3.42,.74,.23,0,-.20,a+.12);
    }
    finishSurface(s,rotor.b.finish(joint,"laminatedPropeller"));return joint;
  }

  function turnipVisitor(s,kit){
    const pivot=new THREE.Group();pivot.name="castleTurnipVisitor";s.root.add(pivot);
    const c=builder(kit),{b,cyl,rod}=c,coat=0x302d35;
    rod(v(0,0,0),v(-.03,1.96,.05),.095,0x715646,true);
    for(const sign of [-1,1]){
      rod(v(0,1.71,0),v(sign*.94,1.78,.04),.17,coat,true);
      b.add("blob",0xd1bfa4,sign*.98,1.75,.035,.13,.085,.08);
      b.add(kit.cone,coat,sign*.14,.92,.03,.45,.85,.31,.11,0,sign*.22);
    }
    b.add("sphere",coat,0,1.42,0,.31,.51,.19);
    b.add(kit.petal,0xe5d6b9,0,1.64,-.18,.14,.19,.036);
    b.add(kit.petal,0xab5c55,0,1.69,-.20,.15,.052,.04);
    b.add("sphere",0xe2d4b2,0,2.06,0,.22,.225,.2);
    for(const sign of [-1,1])b.add("blob",0x342e2b,sign*.088,2.08,-.176,.033,.037,.025);
    b.add(kit.cone,0xa5684f,-.01,2.02,-.24,.079,.19,.08,-1.2);
    cyl(coat,-.045,2.26,0,.65,.057,.53,0,0,.10);cyl(coat,-.072,2.42,0,.36,.34,.32,0,0,.10);
    cyl(0x805d50,-.058,2.32,0,.37,.065,.33,0,0,.10);
    const m=c.b.finish(pivot,"tailcoatHatAndCrossbar");m.castShadow=true;pivot.scale.setScalar(1.28);
    // Survey the port flank once. Each bin holds the outermost metal or timber in the
    // visitor's travel corridor, including head/arms, with a margin for suspension travel.
    const levels=new Float32Array(77).fill(-9.7),shells=[];
    s.root.updateMatrixWorld(true);
    for(const assembly of [s.upperFrame,s.engineCradle,s.root.getObjectByName("walkingCastleHullAndRoofline")]){
      assembly.traverse(o=>{
        if(!o.isMesh)return;
        if(o.name==="turretShell"||o.name==="rivetedBoilerArmor")shells.push(o);
        const geo=o.geometry,attr=geo.attributes.position,idx=geo.index;
        const box=new THREE.Box3().setFromObject(o);
        if(box.max.z< -6||box.min.z>0||box.min.x> -8)return;
        const pts=[v(0,0,0),v(0,0,0),v(0,0,0)];
        for(let i=0,n=idx?idx.count:attr.count;i<n;i+=3){
          for(let j=0;j<3;j++)pts[j].fromBufferAttribute(attr,idx?idx.getX(i+j):i+j).applyMatrix4(o.matrixWorld);
          const [a,b,c]=pts;
          if(Math.max(a.z,b.z,c.z)< -6||Math.min(a.z,b.z,c.z)>0)continue;
          const from=Math.max(0,Math.floor(Math.min(a.y,b.y,c.y)-3.7)+68);
          const to=Math.min(76,Math.ceil(Math.max(a.y,b.y,c.y)) +68);
          const x=Math.min(a.x,b.x,c.x)-1.8;
          for(let k=from;k<=to;k++)levels[k]=Math.min(levels[k],x);
        }
      });
    }
    const clearance=y=>levels[THREE.MathUtils.clamp(Math.round(y)+68,0,76)];
    const stops=[],mounts=[];
    for(const [y,z] of [[1.18,-3.6],[-4.3,-2.8],[-10.2,-3.9],[-17.4,-2.3],[-24.3,-3.55],[-31.2,-3.8],[-38.1,-2.2],[-44.5,-3.4],[-51.7,-2.7]]){
      const hit=outerSkin(shells,v(0,y-.2,z),v(-1,0,0)),owner=hit?hit.object:s.root;
      const x=clearance(y)-.75,heel=hit?hit.point.x+.45:-roofBounds.half+.22;
      const ledge=builder(kit),tip=v(x,y,z);
      if(!hit){
        ledge.rod(v(heel,-.46,z),v(heel,y,z),.19,wood);
        ledge.b.box(iron,heel,.04,z,.37,.08,.66);
      }
      for(const off of [-.35,.35]){
        ledge.rod(v(heel,y-.30,z+off),v(x-.40,y-.30,z+off),.17,iron);
        ledge.rod(v(heel,y-1.55,z+off),v(x+.3,y-.30,z+off),.15,wood);
      }
      for(let j=0;j<3;j++)ledge.b.box(j===1?0x80694e:wood,x+(j-1)*.33,y-.11,z,.32,.22,1.03);
      const perch=ledge.b.finish(s.root,"outerMaintenanceStep");finishSurface(s,perch);
      owner.attach(perch);stops.push(tip.clone());mounts.push({owner,local:owner.worldToLocal(tip)});
    }
    return {pivot,stops,mounts,clearance,at:0,next:1,start:0,wait:21+s.r()*28,duration:2.7};
  }
  function visit(s,t){
    const e=s.castle.visitor;
    if(t<e.start){e.start=t;e.wait=32;e.at=0;e.next=1;}
    for(const i of [e.at,e.next]){
      const m=e.mounts[i];m.owner.localToWorld(e.stops[i].copy(m.local));
      s.root.worldToLocal(e.stops[i]);
    }
    const a=e.stops[e.at],b=e.stops[e.next],elapsed=t-e.start-e.wait;
    if(elapsed<=0){e.pivot.position.copy(a);e.pivot.rotation.z=.045*Math.sin(t*1.4);return;}
    const u=Math.min(1,elapsed/e.duration),arc=Math.sin(Math.PI*u);
    const pos=e.pivot.position.copy(a).lerp(b,u);
    pos.y+=4.8*4*u*(1-u);
    // Jump outboard before changing levels. The most protruding point over the whole hop
    // sets the bend, so a taller turret cannot clip the descent.
    const high=Math.ceil(Math.max(a.y,b.y)+5),low=Math.floor(Math.min(a.y,b.y));
    let outside=Math.min(a.x,b.x);
    for(let y=low;y<=high;y++)outside=Math.min(outside,e.clearance(y)-1.2);
    pos.x=Math.min(pos.x,pos.x+(outside-pos.x-1.5)*Math.min(1,arc*3.2));
    if(u>0&&u<1)pos.x=Math.min(pos.x,e.clearance(pos.y));
    e.pivot.rotation.z=arc*.22;
    if(u===1){
      e.pivot.position.copy(b);e.at=e.next;
      e.next=e.at===0?1:e.at===e.stops.length-1?e.at-1:e.at+(s.r()<.52?1:-1);
      e.duration=1.65+.065*e.stops[e.next].distanceTo(b);e.start=t;e.wait=24+s.r()*51;
    }
  }

  // Each parcel is indexed by its birth tick. After emission it lives in pasture space:
  // the moving deck passes underneath while buoyancy, shear and entrainment disperse it.
  function chimneyPlumes(s,stacks){
    const perStack=s.mobile?10:18,count=stacks.length*perStack,life=10.8;
    const base=new THREE.PlaneGeometry(2,2),geo=new THREE.InstancedBufferGeometry();
    geo.index=base.index;geo.setAttribute("position",base.attributes.position);base.dispose();
    const centres=new THREE.InstancedBufferAttribute(new Float32Array(count*3),3);
    const parcels=new THREE.InstancedBufferAttribute(new Float32Array(count*4),4);
    const fuels=new THREE.InstancedBufferAttribute(new Float32Array(count),1);
    centres.setUsage(THREE.DynamicDrawUsage);parcels.setUsage(THREE.DynamicDrawUsage);fuels.setUsage(THREE.DynamicDrawUsage);
    geo.setAttribute("centre",centres);geo.setAttribute("parcel",parcels);
    geo.setAttribute("coal",fuels);geo.instanceCount=count;
    const size=128,data=new Uint8Array(size*size*4);
    for(let i=0;i<data.length;i+=4){data[i]=Math.floor(s.r()*256);data[i+1]=data[i];data[i+2]=data[i];data[i+3]=255;}
    const noise=new THREE.DataTexture(data,size,size,THREE.RGBAFormat);
    noise.minFilter=noise.magFilter=THREE.LinearFilter;noise.wrapS=noise.wrapT=THREE.RepeatWrapping;noise.needsUpdate=true;
    const m=new THREE.ShaderMaterial({
      transparent:true,depthWrite:false,uniforms:{volumeNoise:{value:noise}},
      vertexShader:`attribute vec3 centre; attribute vec4 parcel; attribute float coal;
        varying vec2 disc; varying vec4 puff; varying float sootLoad;
        void main(){disc=position.xy;puff=parcel;sootLoad=coal;vec4 eye=modelViewMatrix*vec4(centre,1.);
          eye.xy+=disc*parcel.x;gl_Position=projectionMatrix*eye;}`,
      fragmentShader:`uniform sampler2D volumeNoise; varying vec2 disc; varying vec4 puff; varying float sootLoad;
        float n3(vec3 p){vec3 i=floor(p),f=fract(p);f=f*f*(3.-2.*f);
          vec2 a=i.xy+vec2(37.,17.)*i.z+f.xy+.5;
          return mix(texture2D(volumeNoise,a/128.).r,texture2D(volumeNoise,(a+vec2(37.,17.))/128.).r,f.z);}
        void main(){float rr=dot(disc,disc);if(rr>.995)discard;
          float span=sqrt(1.-rr),depth=0.,illum=0.;
          for(int i=0;i<${s.mobile?4:6};i++){
            float h=(float(i)+.5)/${s.mobile?"4.":"6."};
            vec3 p=vec3(disc,(2.*h-1.)*span);
            vec3 q=p*2.7+vec3(puff.z,puff.y*2.3,puff.z*.34);
            float eddy=.66*n3(q)+.34*n3(q*2.34+3.1);
            float density=smoothstep(.10,.58,1.-length(p)+.83*(eddy-.52));
            depth+=density;illum+=density*(.55+.31*dot(p,vec3(-.52,.78,.35))+.18*eddy);}
          float alpha=(1.-exp(-depth*span*mix(.47,.78,sootLoad)))*puff.w;
          float scatter=clamp(illum/max(.01,depth),0.,1.);
          float age=smoothstep(.07,.91,puff.y);
          vec3 coalColor=mix(vec3(.006,.008,.011),vec3(.062,.068,.080),age)*(.50+scatter*.71);
          vec3 exhaustColor=mix(vec3(.070,.077,.088),vec3(.25,.265,.275),age)*(.62+scatter*.56);
          vec3 soot=mix(exhaustColor,coalColor,sootLoad);
          gl_FragColor=vec4(soot,alpha);
          #include <tonemapping_fragment>
          #include <colorspace_fragment>
        }`
    });
    m.map=noise;
    const clouds=mesh(s.root,geo,m,"risingChimneyExhaust");clouds.frustumCulled=false;
    const all=Array.from({length:count},()=>({p:v(0,0,0),sort:0}));
    const direction=v(0,0,-1);
    const hash=n=>{const k=Math.sin(n*127.1+311.7)*43758.5453;return k-Math.floor(k);};
    const births=stacks.map(()=>Array.from({length:perStack},()=>({tick:NaN,point:v(0,0,0)})));
    return t=>{
      s.upperFrame.updateMatrix();
      camera.getWorldDirection(direction);
      for(const [i,[x,z,y,r,coal]] of stacks.entries()){
        const interval=life/perStack,clock=t+i*.937,latest=Math.floor(clock/interval);
        for(let j=0;j<perStack;j++){
          const birth=latest-j,age=clock-birth*interval,u=age/life,id=birth+i*971;
          const p=all[i*perStack+j],seed=hash(id),spread=age*.22;
          const origin=births[i][wrap(birth,perStack)];
          if(origin.tick!==birth){
            origin.tick=birth;origin.point.set(x,y,z).applyMatrix4(s.upperFrame.matrix);
          }
          const flow=1-Math.exp(-age*.74);
          p.p.set(origin.point.x+age*(1.23+seed*.34)+.087*age*age+spread*Math.sin(seed*8+age*.49),
            origin.point.y+age*(1.48+.13*r)+2.8*flow+spread*.75*Math.sin(seed*7+age*.51),
            origin.point.z+age*travelSpeed+age*.12+spread*Math.cos(seed*6+age*.48));
          p.size=r*(.88+.35*seed)+age*(.50+.16*seed);
          p.u=u;p.seed=seed*55;p.fuel=coal;
          const feed=.77+.23*Math.sin(birth*.54+i*1.7)**2;
          p.opacity=(.66+.19*seed)*feed*smooth(age,0,.32)*(1-smooth(u,.43,1));p.sort=p.p.dot(direction);
        }
      }
      // Sort a separate list: the identity and birth history of a parcel never depend on view direction.
      all.sort((a,b)=>b.sort-a.sort);
      for(let i=0;i<count;i++){
        const e=all[i];centres.setXYZ(i,e.p.x,e.p.y,e.p.z);
        parcels.setXYZW(i,e.size,e.u,e.seed,e.opacity);fuels.setX(i,e.fuel);
      }
      centres.needsUpdate=parcels.needsUpdate=fuels.needsUpdate=true;
    };
  }

  function makeHull(s,kit){
    let c=builder(kit),{b,cyl,rod}=c;
    const start=s.root.children.length;
    const rust=[0x494044,0x60504a,0x64514b];
    const cold=[0x333b46,0x424a50,0x48545e];
    const crown=[0x515759,0x5a6060,0x666961];
    const bulbs=[
      {x:-.7,y:-19.9,z:2.7,rx:20.7,ry:17.65,rz:24.2,palette:rust,seed:.9},
      {x:-7.6,y:-9.5,z:-3.3,rx:11.5,ry:8.10,rz:15.9,palette:cold,seed:2.3},
      {x:1.9,y:-8.7,z:-19.7,rx:10.25,ry:7.6,rz:9.30,palette:crown,seed:1.2},
      {x:2.85,y:-21.1,z:-24,rx:11.15,ry:8.25,rz:9.10,palette:rust,seed:1.6},
      {x:3.6,y:-28.25,z:-27.4,rx:8.95,ry:3.65,rz:8.3,palette:[0x5b5049,0x706056,0x4c4650],seed:2.4},
      {x:-17.1,y:-18.05,z:-3.2,rx:7.3,ry:9.25,rz:11.05,palette:rust,seed:3.2},
      {x:18.15,y:-15.3,z:6.45,rx:7.2,ry:10.6,rz:8.75,palette:cold,seed:4.5},
      {x:-12.55,y:-10.3,z:18.8,rx:6.95,ry:8.2,rz:9.05,palette:rust,seed:1.0},
      {x:9.8,y:-18.2,z:22.4,rx:12.15,ry:10.5,rz:8.1,palette:cold,seed:3.9},
      {x:-8.75,y:-29.25,z:-12.8,rx:8.3,ry:6.75,rz:9.2,palette:cold,seed:4.9}
    ];
    for(const pod of bulbs){
      const adjacent=bulbs.filter(other=>other!==pod&&
        Math.hypot((pod.x-other.x)/(pod.rx+other.rx),(pod.y-other.y)/(pod.ry+other.ry),
          (pod.z-other.z)/(pod.rz+other.rz))<1.2);
      armoredBulb(s,c,kit,pod,adjacent);
    }

    // Brass eyes above the overlapping front plates, with a long, asymmetric lower jaw.
    for(const [x,y,z,diam,angle] of [[-1.6,-7.15,-28.65,3.48,-.33],[5.04,-6.5,-29.11,2.81,.23],[-4.7,-19.8,-31.0,2.0,-.57],[7.5,-20.2,-32.07,1.94,.48]]){
      porthole(c,kit,v(x,y,z),v(Math.sin(angle),0,-Math.cos(angle)),diam,y>-10?0x3c4949:0x252728);
    }
    // The nose is a weather-beaten projecting half-door, with one hanging shutter.
    const nose=builder(kit);
    nose.b.box(0x695046,1.85,-19.5,-32.78,2.94,3.62,.49,.10,-.11,-.05);
    for(let i=0;i<5;i++){
      nose.b.box(wood,.63+i*.58,-19.35+s.r()*.27,-33.10,.52,3.08+s.r()*.30,.18,.095,-.10,-.045);
    }
    nose.b.box(0x42504a,1.83,-18.54,-33.26,2.86,.14,.13,0,-.08,-.10);
    const gate=nose.b.finish(s.root,"rivetedSnoutShutter");finishSurface(s,gate,false,{roof:0x865246,wall:0xaaa894,door:wood,seed:.75});
    const mouthBack=v(3.25,-25.6,-32.28),mouthFront=v(3.65,-25.75,-34.65);
    const mouthDir=mouthFront.clone().sub(mouthBack).normalize();
    b.add("sphere",0x221d1c,3.6,-25.6,-33.05,7.30,1.59,2.1,0,.12,.047);
    duct(c,kit,[v(-3.95,-25.7,-32.9),v(-1.7,-27.1,-34.7),v(3.5,-27.55,-35.32),
      v(8.3,-26.9,-34.3),v(10.2,-25.4,-32.1)],.62,0x654b3d,false);
    for(let i=0;i<12;i++){
      const u=(i-5.5)/5.5,xx=3.44+u*6.85,zz=mouthFront.z+(1-Math.sqrt(1-u*u))*3.95,yy=-24.82+.36*Math.sin(u*3.4);
      const slab=.72+s.r()*.33,drop=.92+s.r()*1.40;
      if(i===3||i===8)continue;
      b.box([0x6c503d,0x78563d,0x473529,0x8b6c4a][i%4],xx,yy+.44-drop*.26,zz-1.00,slab,drop,.23,.12,-u*.32,.16*u+(s.r()-.5)*.20);
      b.add(kit.petal,0x5c4431,xx-.10,yy+.41-drop*.73,zz-1.00,slab*.46,.28,.15);
      b.add(kit.petal,0xad9173,xx,yy+.64,zz-.11,.112,.092,.11);
    }
    rod(mouthBack.clone().add(v(-7.5,.32,1.4)),mouthBack.clone().add(v(6.45,-.23,.67)),.31,soot,true);
    porthole(c,kit,v(-3.15,-26.94,-33.23),mouthDir,1.54,0x544f45);
    porthole(c,kit,v(10.1,-26.44,-32.3),v(.46,0,-1).normalize(),1.3,0x544f45);

    // Oversized ribbed elbows crawl over the boiler and connect to separate side tanks.
    const pipes=[
      {p:[v(-4.7,-20.9,-30.2),v(-9.6,-21.32,-31.2),v(-15.2,-19.65,-25.4),v(-17.6,-16.5,-22.1),v(-17.8,-13.4,-22)],r:.91,c:0x535b62},
      {p:[v(-23,-20.9,-12.3),v(-26.7,-19.6,-9.1),v(-26.1,-23.6,-3.2),v(-20.4,-30.1,3.6),v(-17.8,-31.9,8.6)],r:1.30,c:0x747b76},
      {p:[v(-15.6,-10.9,8.0),v(-23.1,-11.8,9.1),v(-26.0,-16.4,13.05),v(-25,-22.0,18.8),v(-20.4,-24.7,23.4)],r:1.09,c:0x81685a},
      {p:[v(9.5,-16.9,-23.5),v(14.8,-17.25,-25.7),v(21,-21.50,-18),v(23.6,-22.8,-9.4),v(19.5,-19.8,-6.6)],r:1.02,c:0x69716a},
      {p:[v(21,-10.2,-1),v(27.5,-10.1,3.6),v(29.5,-17.45,10.15),v(22.15,-22.5,19.2),v(15,-21.3,26.5)],r:1.18,c:0x777f78},
      {p:[v(17.35,-26.15,7.35),v(23.5,-26.2,12.7),v(22.4,-29.4,22.5),v(17.9,-29.15,26.35),v(14.4,-26.3,26.2)],r:.74,c:0x9c7560},
      {p:[v(-8.5,-28,-17),v(-10,-30,-22),v(-12.5,-31,-23),v(-14,-29,-18),v(-12,-24,-14)],r:.86,c:0x657074}
    ];
    for(const pipe of pipes)duct(c,kit,pipe.p,pipe.r,pipe.c);

    for(const side of [-1,1]){
      for(const [i,z] of [-16,1,15,23].entries()){
        const dir=v(side,.0,i%2?.22:-.18).normalize(),p=v(side*(18+(i%2)*3.2),-16.4-(i%3)*5.3,z);
        porthole(c,kit,p,dir,1.46+(i%3)*.51,i%2?0x534b3b:0x252728);
      }
    }
    const homes=[
      {x:-11.8,y:-5.5,z:-9.3,w:5.35,d:4.5,h:3.65,tilt:-.12,turn:-.72,roof:0x916043,wall:0xbcb6a1,door:0x698273,awning:true},
      {x:-16.6,y:-9.6,z:-16.05,w:4.65,d:4.15,h:3.42,tilt:.13,turn:-1.95,roof:0x8e5144,wall:0xc1b59d,chase:1.3},
      {x:-20.4,y:-14.6,z:-.7,w:5.35,d:4.42,h:4.46,tilt:-.138,turn:-1.29,roof:0x776048,wall:0xb1ad9e,awning:true},
      {x:-21.65,y:-24.45,z:-10.6,w:4.45,d:3.15,h:3.15,tilt:.14,turn:-1.21,roof:0x905846,wall:0xc4b8a0,chase:.85},
      {x:-21.65,y:-19.75,z:13.8,w:5.0,d:4.35,h:2.91,tilt:.16,turn:-1.40,roof:0x685550,wall:0xc8bda1},
      {x:12.42,y:-4.65,z:8.91,w:4.77,d:4.05,h:3.32,tilt:.064,turn:1.35,roof:0x93774f,wall:0xc9bb9d,awning:true},
      {x:15.1,y:-10.4,z:-16.1,w:4.42,d:3.8,h:3.53,tilt:-.16,turn:1.95,roof:0xa46448,wall:0xc0b6a3},
      {x:20.75,y:-17.28,z:-2.44,w:4.32,d:3.64,h:3.57,tilt:.12,turn:1.39,roof:0x7e594a,wall:0xc7baa6,awning:true},
      {x:23.08,y:-22.9,z:11.8,w:4.72,d:3.8,h:3.41,tilt:-.12,turn:1.55,roof:0x947245,wall:0xc1ae93},
      {x:4.91,y:-14.1,z:27.1,w:5.38,d:3.77,h:3.78,tilt:.12,turn:-.12,roof:0x80614a,wall:0xc0b097,door:0x7c6b84,chase:1.85},
      {x:-8.4,y:-25.7,z:27.2,w:4.98,d:4.12,h:3.52,tilt:-.13,turn:.1,roof:0x9a5b43,wall:0xc2bda9,awning:true},
      {x:-10.57,y:-4.6,z:22.2,w:4.28,d:3.87,h:3.68,tilt:.08,turn:-.19,roof:0x856d48,wall:0xb3b099,chase:1.5},
      {x:1.6,y:-11.85,z:-26.58,w:4.95,d:3.7,h:2.61,tilt:-.08,turn:Math.PI-.11,roof:0x995744,wall:0xc3b5a1,awning:true},
      {x:5.54,y:-33.2,z:-22,w:4.2,d:3.7,h:2.52,tilt:.11,turn:Math.PI-.37,roof:0x7a583f,wall:0xb8b3a0},
      {x:-9.9,y:-13.2,z:-23.4,w:4.15,d:4.14,h:3.01,tilt:-.16,turn:-2.43,roof:0x865645,wall:0xc4bba4,chase:.73},
      {x:-10.9,y:-20.4,z:-26.8,w:3.45,d:2.61,h:2.71,tilt:.16,turn:2.98,roof:0x78564e,wall:0xcbb796},
      {x:-16.91,y:-25.2,z:24.55,w:3.95,d:3.44,h:2.96,tilt:-.19,turn:-1.1,roof:0x6f6251,wall:0xc0af9b,awning:true}
    ];
    const skins=s.root.children.filter(o=>o.name==="rivetedBoilerArmor");
    for(const home of homes)cottage(s,kit,home,skins);
    for(const [bx,by,bz] of [[-17.1,-4.25,-4.3],[23.1,-16.6,2.8],[-23.76,-14.4,3.61]]){
      const sign=bx>0?1:-1;
      for(const pz of [-.51,.54])rod(v(bx,by,bz+pz),v(bx+sign*.19,by+1.68,bz+pz),.049,0x806e53);
      rod(v(bx+sign*.19,by+1.76,bz-.58),v(bx+sign*.19,by+1.76,bz+.61),.087,wood);
      for(let k=0;k<24;k++){
        const p=s.r(),y=by+.27+p*1.64,x=bx+sign*(.24+Math.sin(p*9+k*.32)*.18),z=bz+Math.cos(k*2.25)*.55;
        b.add("blob",[0x45694d,0x6d854e,0x859852,0x4f7547][k%4],x,y,z,.20,.19,.19,0,k*.72,.12);
      }
    }
    for(const balcony of [
      {x:-16.3,y:-4.25,z:-5.6,w:4.65,d:5.9,side:-1,door:true},
      {x:-22.45,y:-9.3,z:-14.4,w:4.39,d:5.77,side:-1},
      {x:-25.0,y:-14.4,z:2.0,w:4.25,d:7.0,side:-1,door:true},
      {x:-24.4,y:-20.3,z:15.5,w:3.68,d:6.8,side:-1},
      {x:-17.0,y:-27.15,z:-16.8,w:3.54,d:5.5,side:-1,plants:false,door:true},
      {x:15.09,y:-2.1,z:3.64,w:4.19,d:7.15,side:1,door:true},
      {x:21.0,y:-8.25,z:-7.05,w:4.68,d:7.4,side:1},
      {x:24.2,y:-16.6,z:1.5,w:4.89,d:6.25,side:1,door:true},
      {x:26.12,y:-22.38,z:11.93,w:3.19,d:6.15,side:1},
      {x:14.8,y:-12.82,z:26.2,w:4.35,d:5.95,side:1},
      {x:-12.95,y:-14.25,z:30.55,w:4.99,d:4.43,side:-1,door:true}
    ]){
      const deck=builder(kit);terrace(s,deck,kit,balcony);
      const gallery=deck.b.finish(s.root,"castleGardenTerrace");
      gallery.userData.level=balcony.y;gallery.castShadow=true;finishSurface(s,gallery);
    }
    stair(c,kit,v(-17.8,-4.25,-3.0),v(-20.48,-9.3,-10.22),1.13);
    stair(c,kit,v(-23.48,-14.4,5.24),v(-23.0,-20.3,12.6),.98);
    stair(c,kit,v(15.99,-2.1,.62),v(18.9,-8.25,-3.68),1.12);
    stair(c,kit,v(24.97,-16.6,4.35),v(25.81,-22.38,9.12),.93);
    stair(c,kit,v(-9.5,.016,17.95),v(-15.8,-4.25,21.45),1.01);

    // Silhouette-breaking steampunk hardware: riveted boiler drums, crooked side exhaust vents,
    // iron structural buttress ribs & exposed brass piston struts breaking the smooth hull curves.
    for(const [bx,by,bz,rad,len,rz,col] of [
      [-23.4,-16.8,-4.2,2.15,7.4,.36,0x556973],
      [22.8,-12.6,-6.8,1.95,6.8,-.32,0x7d5748],
      [-15.4,-24.6,-21.8,1.75,5.9,.28,0x4c6169],
      [18.2,-23.2,-14.5,1.85,6.2,-.41,0x855c47]
    ]){
      cyl(col,bx,by,bz,rad,len,rad,0,0,rz);
      for(const off of [-len*.34,0,len*.34]){
        cyl(iron,bx-Math.sin(rz)*off,by+Math.cos(rz)*off,bz,rad*1.08,.34,rad*1.08,0,0,rz);
      }
      // Structural iron mounting brackets anchoring each boiler drum into the hull.
      const dir=bx<0?1:-1;
      rod(v(bx,by+len*.25,bz),v(bx+dir*4.2,by+len*.35,bz),.34,iron);
      rod(v(bx,by-len*.25,bz),v(bx+dir*4.6,by-len*.15,bz),.34,iron);
      // Brass pressure cap & valve wheel.
      cyl(brass,bx-Math.sin(rz)*(len*.53),by+Math.cos(rz)*(len*.53),bz,rad*.58,.52,rad*.58,0,0,rz);
    }
    // Crooked secondary industrial exhaust pipes jutting asymmetrically from the shoulders.
    for(const [sx,sy,sz,dx,dy,dz,rad] of [
      [-18.8,-8.2,-10.4,-4.2,6.8,-2.4,.78],
      [17.4,-7.5,11.2,3.9,7.4,2.1,.72],
      [-14.2,-14.0,-24.2,-3.6,5.8,-3.1,.68],
      [13.6,-16.8,23.8,3.4,6.4,2.8,.70]
    ]){
      const p0=v(sx,sy,sz),p1=v(sx+dx*.55,sy+dy*.45,sz+dz*.55),p2=v(sx+dx,sy+dy,sz+dz);
      rod(p0,p1,rad,0x49565e);rod(p1,p2,rad*.86,0x5e524a);
      cyl(copper,p2.x,p2.y+.25,p2.z,rad*1.28,.46);
      cyl(iron,p2.x,p2.y+.65,p2.z,rad*1.02,.52);
    }
    // External diagonal iron trusses & brass linkage rods lacing across the lower flanks.
    for(const [a,d,col,rad] of [
      [v(-21.2,-13.0,-11.5),v(-15.5,-26.5,-16.2),iron,.28],
      [v(-22.5,-17.5,2.2),v(-16.0,-28.0,-6.5),brass,.24],
      [v(20.6,-10.5,-3.2),v(24.5,-21.2,6.4),iron,.28],
      [v(17.2,-19.8,-17.5),v(11.4,-29.2,-23.0),brass,.24]
    ]){
      rod(a,d,rad,col);
      b.add("blob",brass,a.x,a.y,a.z,rad*2.2,rad*2.2,rad*2.2);
      b.add("blob",brass,d.x,d.y,d.z,rad*2.2,rad*2.2,rad*2.2);
    }

    const fittings=b.finish(s.root,"salvagedEngineRoom");finishSurface(s,fittings);
    const belly=new THREE.Group();belly.name="suspendedLowerHull";
    belly.position.set(cradleOffset.x,cradleY,cradleOffset.z);
    belly.scale.set(cradleScale.x,cradleScale.y,cradleScale.z);
    const salvaged=s.root.children.slice(start);s.root.add(belly);
    for(const item of salvaged){belly.add(item);item.position.y-=cradleY-lowerDeck;}
    s.engineCradle=belly;
    c=builder(kit);({b,cyl,rod}=c);
    // The compact roof continues into the boiler through crooked metal saddles and support trusses.
    for(const side of [-1,1]){
      for(const z of [-9.3,1.4,12.4,19.5]){
        rod(v(side*9.32,-.41,z),v(side*12.0,-5.9,z+.55),.47,0x4d5250);
        rod(v(side*8.96,-.62,z),v(side*7.0,-6.9,z+2.85),.29,0x82674f,true);
        b.box(0x947a57,side*9.18,-.56,z,.82,.49,.61);
      }
      duct(c,kit,[v(side*9,-1.2,-11.9),v(side*11.1,-2.0,-9.8),v(side*12.4,-3.9,2),v(side*12.1,-3.7,16.1),v(side*8.9,-1.2,20.65)],.49,0x7d6b59);
    }
    const mastBase=v(-12.65,-.18,12.75),mastTop=v(-13.43,7.66,13.85);
    rod(mastBase,mastTop,.205,0x675046,true);
    rod(mastTop.clone().add(v(-2.18,-1.15,0)),mastTop.clone().add(v(1.45,-1.17,-.23)),.095,0x9d8363,true);
    b.add(kit.petal,0xa18b69,mastTop.x,mastTop.y+.08,mastTop.z,.26,.27,.26);
    const roofRig=c;
    c=builder(kit);({b,cyl,rod}=c);
    const smoke=[],coalLoad=[.96,.90,.69,.25,.48,.17];
    for(const [x,y,z,lean,height,radius] of [[11.8,-10.0,17,5.1,19.1,1.35],[16.75,-11.05,20.95,6.42,21.65,1.08],[5.24,-8.65,24.42,3.6,14,1.8],[-15.23,-8.45,16.6,-2.34,14.15,1.33],[-11.58,-10.36,20,-1.45,14.88,.79],[13.8,-8.7,-13.8,1.35,10.1,.49]]){
      const point=v(x+lean,y+height,z+(lean>0?3.75:2.25));
      const kink=lean>0?1:-1;
      const points=[v(x-2*kink,y-13,z-1),v(x-2.9*kink,y-6,z-2),v(x+.6*kink,y+.5,z),
        v(x+lean*.43,y+height*.35,z+.6),v(x+lean*.22,y+height*.60,z+2.7),point];
      for(const f of [.34,.66,.87]){
        const p=new THREE.CatmullRomCurve3(points).getPointAt(f);
        cyl(0x655a50,p.x,p.y,p.z,radius*2.22,.38,radius*2.22,.04,0,-lean*.026);
      }
      duct(c,kit,points,radius,0x74594d);
      const dir=point.clone().sub(points[points.length-2]).normalize();
      rod(point.clone().addScaledVector(dir,-.28),point.clone().addScaledVector(dir,.18),radius*2.36,0x725b49,true);
      rod(point.clone().addScaledVector(dir,.17),point.clone().addScaledVector(dir,.23),radius*1.86,soot,true);
      smoke.push([point.x+dir.x*.25,point.z+dir.z*.25,point.y+dir.y*.28,radius,coalLoad[smoke.length]]);
    }
    s.flues=b.finish(s.root,"rivetedUpperFlues");finishSurface(s,s.flues);
    c=roofRig;({b,cyl,rod}=c);
    // Roof is a single, compact playable deck above the boiler shell. No hidden top deck overlaps it.
    const {half,low,high}=roofBounds;
    for(const side of [-1,1]){
      const x=half*side,z=side<0?low:high;
      b.box(wood,x,-.48,(low+high)*.5,.37,.81,high-low);
      for(const [z0,length] of [[-11.11,1.4],[-6.10,2.17],[.12,1.77],[7.55,2.72],[16.15,2.59]]){
        b.box(0x665b4f,x+side*.17,-.35,z0,.09,.36,length,0,side*.03,.033);
        for(const zz of [z0-.32,z0+.47])b.add("blob",0x8e7960,x+side*.24,-.28,zz,.09,.092,.095);
      }
      b.box(wood,0,-.48,z,half*2,.81,.29);
      salvageFence(c,kit,v(x,0,low),v(x,0,high));
      const fromZ=side<0?low:high;
      salvageFence(c,kit,v(-half,0,fromZ),v(half,0,fromZ));
      for(const zz of [-10.1,2.8,18.1]){
        cyl(iron,x-side*.39,.78,zz,.071,1.53);
        cyl(brass,x-side*.39,1.51,zz,.34,.1);
        b.box(gold,x-side*.39,1.33,zz,.232,.287,.227);
        b.add(kit.cone,0xa57652,x-side*.39,1.64,zz,.35,.151,.35);
      }
      for(const z0 of [-11.15,20.73])garden(c,kit,s,side*(half-.72),.0,z0,.72,.68,[0xcf9967,0xf0c795,0xc7a1c2]);
    }
    const hardware=b.finish(s.root,"walkingCastleHullAndRoofline");finishSurface(s,hardware);hardware.castShadow=true;
    return smoke;
  }
  function chainBasket(s,near){
    const config=window.AIBAHoopDynamics?.netConfig||{cols:12,rows:6,depth:.46,topR:.285,botR:.17},{cols,rows,depth,topR,botR}=config;
    const sim=near&&netMesh?.name==="clothNet"?AIBAHoopDynamics.state.net:null;
    const hoopZ=near?HOOP.z:COURT.farHoopZ,nodes=[],spans=[];
    const id=(row,col)=>row*cols+wrap(col,cols);
    for(let row=0;row<=rows;row++)for(let col=0;col<cols;col++){
      const u=row/rows,a=(col+.5*(row%2))*tau/cols,r=topR+(botR-topR)*Math.pow(u,.85);
      nodes.push(v(Math.cos(a)*r,HOOP.y-.024-u*depth,hoopZ+Math.sin(a)*r));
      if(row===rows)continue;
      for(const to of [col,col+(row%2?1:-1)]){
        if(row>=3&&((col*7+row*3+(near?0:2))%13<3))continue;
        spans.push([id(row,col),id(row+1,to)]);
      }
    }
    const geo=new THREE.TorusGeometry(1,.21,5,9);
    const mat=new THREE.MeshStandardMaterial({roughness:.86,metalness:.26,envMapIntensity:.018});
    mat.userData.castleReflection=.018;
    const links=new THREE.InstancedMesh(geo,mat,spans.length*2);
    links.name="rustedBasketChain";links.frustumCulled=false;s.root.add(links);
    const dummy=new THREE.Object3D(),dir=v(0,0,0),a=v(0,0,0),b=v(0,0,0);
    const shades=[0x66422e,0x4c3935,0x82715f,0x645649,0x494345].map(linear);
    for(let i=0;i<links.count;i++)links.setColorAt(i,shades[(i*7+Math.floor(i/13))%5]);
    let lastPulse=-1,initial=true;
    return ()=>{
      const pulse=near?netPulse:0;
      if(!initial&&(sim?sim.asleep&&links.userData.sleeping:pulse===lastPulse))return;
      initial=false;links.userData.sleeping=sim?.asleep;lastPulse=pulse;
      const point=(out,i)=>{
        if(sim?.ready)return out.fromArray(sim.pos,i*3);
        out.copy(nodes[i]);const f=Math.floor(i/cols)/rows;
        out.y-=pulse*.095*f*f;out.x+=pulse*.037*f*netPulseDir;return out;
      };
      for(const [i,[start,end]] of spans.entries()){
        point(a,start);point(b,end);dir.subVectors(b,a);const length=dir.length();dir.normalize();
        for(let j=0;j<2;j++){
          dummy.position.copy(a).lerp(b,.25+.50*j);
          dummy.quaternion.setFromUnitVectors(axisY,dir);dummy.rotateY(i*.69+j*Math.PI*.50);
          dummy.scale.set(.015,length*.285,.016);dummy.updateMatrix();links.setMatrixAt(2*i+j,dummy.matrix);
        }
      }
      links.instanceMatrix.needsUpdate=true;
    };
  }
  let hoopFittingsFile;
  async function loadHoopFittings(s,supports,fallback){
    if(!THREE.GLTFLoader)return false;
    if(!hoopFittingsFile){
      hoopFittingsFile=fetch("assets/castle/forged-hoop-fittings.glb").then(response=>{
        if(!response.ok)throw Error("HTTP "+response.status);
        return response.arrayBuffer();
      }).catch(error=>{hoopFittingsFile=null;throw error;});
    }
    try{
      const data=await hoopFittingsFile;
      if(s.root.userData.placeState!==s)return false;
      const {scene:model}=await new THREE.GLTFLoader().parseAsync(data,"");
      if(s.root.userData.placeState!==s){disposeEnvironmentRoot(model);return false;}

      const group=new THREE.Group();group.name="castleForgedFittings";
      model.traverse(part=>{if(part.isMesh){part.castShadow=true;part.receiveShadow=true;}});
      supports.forEach(([z,dir],i)=>{
        const mount=i?model.clone(true):model;
        mount.position.z=z-dir*2.4;mount.rotation.y=dir>0?0:Math.PI;
        group.add(mount);
        if(dir>0)AIBAHoopDynamics.bindSupport(s.root,mount,mount.position.z);
      });
      s.root.add(group);fallback.visible=false;
      return true;
    }catch(error){
      console.warn("Castle hoop fittings unavailable",error);
      return false;
    }
  }
  function hoops(s,kit,supports){
    const fallback=new THREE.Group();fallback.name="forgedHoopFittings";s.root.add(fallback);
    const grain=[0x83817a,0x726f68,0x8a8b86,0x6d6b67,0x7d807f];
    const nearPivot=scene.getObjectByName("boardPivot");
    for(const [z,dir] of supports){
      const timber=builder(kit),fittings=builder(kit);
      const base=z-dir*2.4;
      const panel=new THREE.Group();panel.name=dir>0?"castleNearSalvagedBoard":"castleFarSalvagedBoard";
      const pivot=new THREE.Group();s.root.add(pivot);
      if(dir>0&&nearPivot){pivot.position.copy(nearPivot.position);AIBAHoopDynamics.bindBoard(s.root,pivot);}
      panel.position.set(0,2.95-pivot.position.y,z-pivot.position.z);panel.rotation.y=dir>0?0:Math.PI;
      pivot.add(panel);
      const boards=builder(kit),fasteners=builder(kit);
      // Keep the central impact face at z + .06. Hand-sawn ends and splices
      // vary mainly outside the aim square, which is painted onto the plank faces.
      const rows=[
        [.00,.198,-1.02,.98,0], [.207,.405,-.96,1.02,-.008],
        [.415,.623,-1.00,.93,-.003], [.635,.876,-.91,1.02,-.016],
        [.886,1.100,-.94,.97,-.010]
      ];
      for(const [i,[bottom,top,left,right,inset]] of rows.entries()){
        const x0=dir>0?left:-right,x1=dir>0?right:-left;
        const breakAt=(dir>0?-1:1)*(i===3?.66:.58);
        const pieces=i===3||i===0?[[x0,breakAt-.009],[breakAt+.009,x1]]:[[x0,x1]];
        for(const [j,[a,b]] of pieces.entries()){
          const edge=[new THREE.Vector2(a+.021,bottom+.017),new THREE.Vector2(a+.11,bottom),
            new THREE.Vector2((a+b)*.48,bottom+.009*Math.cos(i*2)),new THREE.Vector2(b-.10,bottom-.009),
            new THREE.Vector2(b-.045,bottom+(i===0?.063:.016)),new THREE.Vector2(b,bottom+.084),
            new THREE.Vector2(b-(i%2?.035:.012),bottom+.103),new THREE.Vector2(b-.006,bottom+.116),
            new THREE.Vector2(b-.016,top-.019),new THREE.Vector2(b-.075,top-.012),
            new THREE.Vector2(b-.113,top-(i===4?.053:.007)),new THREE.Vector2(b-.17,top),
            new THREE.Vector2((a+b)*.49,top+(i===4?.019:-.006)),new THREE.Vector2(a+.07,top-.011),
            new THREE.Vector2(a,top-.044),new THREE.Vector2(a+.032,top-.093)];
          const shape=new THREE.Shape(edge);
          const slab=new THREE.ExtrudeGeometry(shape,{depth:.096+(.018*(i%3)),bevelEnabled:true,bevelSize:.0035,bevelThickness:.0035,bevelSegments:1,curveSegments:1});
          slab.translate(0,0,.058+inset-(.096+.018*(i%3)));
          boards.b.add(slab,grain[(i+j*2+1)%grain.length],0,0,0,1,1,1);slab.dispose();
        }
        for(const side of [-1,1])for(const x of [side*(.69+(i%3)*.024),side*.49]){
          fasteners.b.add("blob",0x63594d,x,bottom+.060,.067+inset,.029,.027,.020);
        }
        const pale=0xbab5a8,fore=.064+inset;
        for(const side of [-1,1]){
          const a=Math.max(.124,bottom+.019),b=Math.min(.474,top-.015);
          if(a<b)fasteners.b.box(pale,side*.285,(a+b)*.50,fore,.023,b-a,.002,0,0,side*.009);
        }
        if(i===0||i===2){
          const yy=i===0?.122:.468;
          for(const [a,b] of [[-.288,-.15],[-.108,.054],[.115,.281]])
            fasteners.b.box(pale,(a+b)*.50,yy,fore,b-a,.022,.002,0,0,-.008);
        }
      }
      // A salvaged strap bridges the split outside the aim square.
      const strapSide=dir>0?-1:1;
      fasteners.b.box(0x4d4945,strapSide*.77,.32,.075,.14,.56,.018,0,0,strapSide*.16);
      for(const h of [.10,.34,.55])fasteners.b.add("blob",0x816c57,strapSide*(.77+.16*(.32-h)),h,.093,.026,.027,.014);
      for(const side of [-1,1]){
        boards.rod(v(side*.65,.04,-.086),v(side*.59,.98,-.089),.112,0x6d5140);
        fasteners.rod(v(side*.54,.21,-.148),v(-side*.21,.80,-.148),.039,iron);
      }
      for(const x of [-.32,.32]){
        fasteners.b.box(0x5b5d53,x,.56,-.108,.070,1.085,.038,0,0,x*.107);
      }
      // The reused rear saddle bridges the wooden battens behind the riveted rim plate.
      fasteners.b.box(0x514943,0,.104,-.125,.70,.138,.054,0,0,-.036);
      fasteners.b.box(0x5f544a,0,.074,-.160,.35,.178,.061,0,0,.035);
      for(const x of [-.115,.115])for(const h of [.027,.134])
        fasteners.b.add("blob",0x85715a,x,h,-.199,.038,.034,.025);
      finishSurface(s,boards.b.finish(panel,"castleBasketBackboards"),false,{timber:"board"});
      finishSurface(s,fasteners.b.finish(panel,"backboardPaintAndFasteners"));

      // One shipwright's timber and a second-hand pipe share the load.
      const foot=v(dir*.42,.07,base-.08*dir),knee=v(dir*.43,1.34,base-.15*dir);
      const joint=v(dir*.16,3.32,base+.37*dir),jaw=v(dir*.10,3.44,z-.14*dir);
      timber.rod(foot,knee,.32,0x76563f);
      timber.rod(knee.clone().add(v(0,-.11,0)),joint,.27,0x8a674e);
      timber.rod(joint,jaw,.29,0x8b6548);
      timber.rod(v(-dir*.55,.08,base-.53*dir),v(-dir*.32,2.11,base-.03*dir),.20,0x785a45);
      timber.rod(v(-dir*.38,1.36,base-.18*dir),v(dir*.32,1.77,base+.02*dir),.154,0x9b7855);
      timber.rod(v(dir*.41,1.85,base+.02*dir),v(dir*.37,3.38,z-.30*dir),.163,0x8a6648);
      duct(fittings,kit,[v(-dir*.59,.06,base+.20*dir),v(-dir*.69,1.37,base+.26*dir),
        v(-dir*.35,2.78,base+.54*dir),v(-dir*.37,3.44,z-.13*dir)],.072,0x68726a,false);
      for(const [x,y,zz,size,angle] of [[foot.x,.115,foot.z,.47,.06],[knee.x,1.39,knee.z,.37,-.08],[joint.x,3.32,joint.z,.32,.16]]){
        fittings.b.box(0x57574b,x,y,zz,size,.16,size,0,.14,angle);
        for(const side of [-1,1]){
          fittings.b.add("blob",0x81745e,x+side*size*.41,y+.08,zz,.057,.038,.053);
        }
      }
      for(let i=0;i<4;i++){
        const z0=base+.39*dir+i*.032*dir;
        fittings.rod(v(dir*.016,3.42-i*.033,z0),v(dir*.31,3.38-i*.031,z0+.022),.035,0xa38b64,true);
      }
      // Exposed bolt shoes lock the supports into the deck joists.
      for(const side of [-1,1]){
        fittings.b.box(0x584e40,side*.51,.031,base, .39,.061,.67,0,side*.10,0);
        for(const q of [-.24,.23])fittings.b.add("blob",0x8f7859,side*.51,.072,base+q,.065,.038,.067);
      }
      const structure=new THREE.Group(),metal=new THREE.Group();
      s.root.add(structure);fallback.add(metal);
      finishSurface(s,timber.b.finish(structure,"salvagedHoopTimbers"),false,{timber:"vertical"});
      finishSurface(s,fittings.b.finish(metal,"forgedHoopFittingParts"));
      if(dir>0){
        AIBAHoopDynamics.bindSupport(s.root,structure,base);
        AIBAHoopDynamics.bindSupport(s.root,metal,base);
      }
    }
    s.hoopFittingsReady=loadHoopFittings(s,supports,fallback);
    s.chainNets=[chainBasket(s,true),chainBasket(s,false)];
  }
  function gears(s,kit){
    const mounts=[];
    for(const side of [-1,1])for(const [k,z] of [-17.2,3.8,18.8].entries()){
      const axle=new THREE.Group();axle.position.set(side*(k===1?22.4:17.4),lowerDeck-29.55-(k%2)*1.1-cradleY,z);
      axle.rotation.y=side*Math.PI/2;s.engineCradle.add(axle);
      const gear=new THREE.Group();gear.name="castleDriveGear";axle.add(gear);
      const {b,cyl,rod}=builder(kit),radius=2.14+(k%2)*.28;
      cyl(0x684438,0,0,0,radius*1.82,.34,radius*1.82,Math.PI/2);
      cyl(brass,0,0,.20,radius*1.69,.12,radius*1.69,Math.PI/2);
      cyl(iron,0,0,.28,radius*1.34,.10,radius*1.34,Math.PI/2);
      cyl(copper,0,0,.47,.92,.44,.92,Math.PI/2);
      for(let j=0;j<16;j++){
        const a=j/16*tau;
        b.box(j%2?copper:brass,Math.sin(a)*radius*.94,Math.cos(a)*radius*.94,.015,.34,.41,.43,0,0,-a);
        if(j%2===0){
          rod(v(0,0,.37),v(Math.sin(a)*radius*.73,Math.cos(a)*radius*.73,.34),.14,copper);
          b.add("blob",brass,Math.sin(a)*radius*.73,Math.cos(a)*radius*.73,.445,.09,.09,.12);
        }
      }
      const bearing=builder(kit);
      bearing.cyl(0x3e4145,0,0,-.58,radius*2.16,1.07,radius*2.12,Math.PI/2);
      bearing.cyl(0x303137,0,0,-.09,radius*1.97,.19,radius*1.95,Math.PI/2);
      finishSurface(s,bearing.b.finish(axle,"recessedGearBearing"));
      finishSurface(s,b.finish(gear,"cogTeethAndSpokes"));
      mounts.push({gear,direction:(k%2?1:-1)*side,offset:k*.56});
    }
    return mounts;
  }
  function makeLegs(s,kit){
    const segments=[],mounts=builder(kit);
    for(const side of [-1,1])for(const [i,z] of [-14.2,15.5].entries()){
      const group=new THREE.Group();group.name="walkingCastleLeg";s.root.add(group);
      const upper=builder(kit),lower=builder(kit),shoe=builder(kit);
      const f=shoe.b;
      for(const [part,code] of [[upper,0],[lower,1]]){
        const col=code?0x4d5b5e:0x514b43;
        part.cyl(col,0,0,0,code?1.36:2.05,.92,code?1.48:2.18);
        part.b.box(code?0x795b46:0x77746a,0,0,-.18,code?.92:1.48,.78,code?1.52:1.96);
        // Heavy riveted outer armor greave + dual parallel load-bearing hydraulic rods.
        part.b.box(iron,side*(code?.78:1.08),0,-.22,.28,.82,code?1.18:1.58);
        for(const n of [-1,1]){
          part.cyl(brass,n*(code?.62:.92),0,.08,.30,.76,.30);
          part.cyl(iron,n*(code?.58:.86),0,-.46,.22,.78,.22);
          for(const y of [-.33,-.16,.10,.36])part.b.box(n>0?copper:0x8e8a73,0,y,0,code?1.38:1.98,.045,code?1.62:2.18);
        }
      }
      f.add("blob",0x534a40,0,-.045,.08,1.03,.41,.91);
      f.add("blob",0x7f6752,0,.033,.055,.88,.27,.69);
      const joints=[[-.65,-.38,-1.18,-1.92],[.03,-.71,.09,-2.35],[.69,-.43,1.29,-1.76]];
      for(const [x,z,ex,ez] of joints){
        const base=v(x,-.18,z),knuckle=v(ex*.81,-.24,ez*.68),tip=v(ex,-.40,ez);
        shoe.rod(base,knuckle,.49,0x624c40,true);
        shoe.rod(knuckle,tip,.30,0x4a4036,true);
        f.add(kit.petal,0xb09672,tip.x,tip.y,tip.z,.195,.126,.29);
        f.add("blob",0x91785b,knuckle.x,knuckle.y+.1,knuckle.z,.295,.224,.255);
      }
      shoe.rod(v(.17,-.22,.35),v(.64,-.41,1.24),.31,0x52473b,true);
      shoe.cyl(0xa48461,0,.23,.04,.80,.23,.92);
      const top=upper.b.finish(group,"upperStrut"),shin=lower.b.finish(group,"lowerStrut"),foot=shoe.b.finish(group,"clawFoot");
      const hinge=builder(kit);
      hinge.cyl(iron,0,0,0,1.91,.69,1.91,0,0,Math.PI/2);
      hinge.cyl(copper,side*.40,0,0,1.83,.22,1.83,0,0,Math.PI/2);
      hinge.cyl(brass,side*.53,0,0,1.52,.095,1.52,0,0,Math.PI/2);
      hinge.cyl(0x4b4f49,side*.60,0,0,1.29,.12,1.29,0,0,Math.PI/2);
      hinge.cyl(copper,side*.70,0,0,.49,.23,.49,0,0,Math.PI/2);
      for(let bolt=0;bolt<8;bolt++){
        const a=bolt/8*tau;
        hinge.b.add("blob",brass,side*.689,Math.sin(a)*.59,Math.cos(a)*.59,.085,.082,.09);
      }
      const joint=hinge.b.finish(group,"kneeJoint");
      const piston=mesh(group,new THREE.CylinderGeometry(.23,.28,1,9),new THREE.MeshLambertMaterial({color:0x8f735d}),"hydraulicPiston");
      top.scale.set(.68,1,.68);shin.scale.set(.47,1,.51);
      foot.scale.set(.73,.85,.74);joint.scale.set(.62,.73,.73);piston.scale.set(.62,1,.62);
      for(const segment of [top,shin,foot,joint,piston]){
        segment.castShadow=true;segment.receiveShadow=true;
      }
      const hip=v(side*(12.65+i*.55),lowerDeck-32.5,z+(i===0?-.7:.5));
      const saddle=v(side*(7.3+i*.4),hip.y+6.4,hip.z+side*.46);
      mounts.rod(saddle,hip,1.32,0x41454c);
      mounts.rod(saddle.clone().add(v(side*3.1,-.7,1.5)),hip,.63,0x595653);
      for(const [out,d,w] of [[0,1.51,.81],[.46,1.17,.24],[.64,.61,.18]])
        mounts.cyl(out===.46?0x786c58:0x46474b,hip.x+side*out,hip.y+.28,hip.z,d,w,d,0,0,Math.PI/2);
      segments.push({top,shin,foot,joint,piston,hip,side,z,phase:(side<0?[0,.29]:[.58,.82])[i]});
    }
    finishSurface(s,mounts.b.finish(s.root,"walkingCastleHipBearings"));
    return segments;
  }
  const segmentDir=new THREE.Vector3(),toFoot=new THREE.Vector3(),fold=new THREE.Vector3();
  const ankle=new THREE.Vector3(),knee=new THREE.Vector3(),anchorA=new THREE.Vector3(),anchorB=new THREE.Vector3();
  function aimBetween(object,a,b){
    segmentDir.subVectors(b,a);const length=segmentDir.length();
    object.position.copy(a).lerp(b,.5);object.quaternion.setFromUnitVectors(axisY,segmentDir.multiplyScalar(1/length));object.scale.y=length;
  }
  function poseLeg(leg,t){
    const p=wrap(t/stepTime+leg.phase,1);let lift=0,z;
    if(p<stance)z=stride*(p/stance-.5);
    else{
      const swing=(p-stance)/(1-stance);
      const reach=smooth(swing,.08,.91);
      z=stride*(.5-reach);
      lift=smooth(swing,0,.39)*(1-smooth(swing,.54,1))*(leg.z>0?1.76:2.13);
    }
    // During stance, the foot moves at grass speed and stays at the contact plane.
    const footX=leg.side*(11.25+.20*lift),footZ=leg.z+z;
    ankle.set(footX,heightAt(footX,footZ-t*travelSpeed)+.45+lift,footZ);
    // The hip stays seated in its bearing throughout stance and swing.
    toFoot.subVectors(ankle,leg.hip);const distance=toFoot.length();toFoot.divideScalar(distance);
    // Project the outward pole onto the hip–ankle plane. From the front the knee clears both ends.
    fold.set(leg.side,.09,leg.z<0?.42:-.38).addScaledVector(toFoot,-fold.dot(toFoot)).normalize();
    const upper=5.15,lower=7.15,along=(upper*upper-lower*lower+distance*distance)/(2*distance);
    knee.copy(leg.hip).addScaledVector(toFoot,along).addScaledVector(fold,Math.sqrt(Math.max(0,upper*upper-along*along)));
    aimBetween(leg.top,leg.hip,knee);aimBetween(leg.shin,knee,ankle);
    anchorA.copy(leg.hip).lerp(knee,.44);anchorA.x+=leg.side*.68;
    anchorB.copy(knee).lerp(ankle,.43);anchorB.x+=leg.side*.46;
    aimBetween(leg.piston,anchorA,anchorB);
    leg.joint.position.copy(knee);leg.joint.rotation.set(z*.067,leg.side*z*.059,0);
    leg.foot.position.copy(ankle);
    if(leg.dust){
      const age=p/.16,visible=age<1;
      leg.dust.visible=visible;
      if(visible){
        leg.dust.position.set(ankle.x+leg.side*age*.45,groundY+.13+age*.7,ankle.z+.48+age*.67);
        leg.dust.scale.set(.91+age*2.18,.39+age*1.2,1);
        leg.dust.material.opacity=Math.sin(age*Math.PI)*.31;
      }
    }
    leg.foot.rotation.set(-lift*.17,-leg.side*.27,leg.side*lift*.051);
  }
  const deckViewPosition=new THREE.Vector3(),deckViewRotation=new THREE.Quaternion();
  const deckPitchAxis=new THREE.Vector3(1,0,0),deckRollAxis=new THREE.Vector3(0,0,1);
  const reducedDeckMotion=global.matchMedia("(prefers-reduced-motion: reduce)");
  function renderWithDeckMotion(s,view,render){
    if(!s?.castle||reducedDeckMotion.matches)return render();
    let heave=0,pitch=0,roll=0;
    for(const leg of s.castle.legs){
      const age=wrap(s.time/stepTime+leg.phase,1)*stepTime;
      if(age>=.46)continue;
      // Attack at contact, then one smaller rebound before the next foot lands.
      const pulse=smooth(age,0,.065)*(1-smooth(age,.30,.46))*Math.exp(-age*7)*Math.cos(age*15);
      heave-=pulse*(leg.z<0?.16:.145);
      pitch-=Math.sign(leg.z)*pulse*.004;
      roll-=leg.side*pulse*.006;
    }
    if(!heave&&!pitch&&!roll)return render();
    const firstPerson=view.userData.firstPerson;
    deckViewPosition.copy(view.position);deckViewRotation.copy(view.quaternion);
    try{
      view.position.y+=heave*(firstPerson?.48:1);
      if(!firstPerson){
        view.rotateOnWorldAxis(deckPitchAxis,pitch);
        view.rotateOnWorldAxis(deckRollAxis,roll);
      }
      view.updateMatrixWorld();
      return render();
    }finally{
      view.position.copy(deckViewPosition);view.quaternion.copy(deckViewRotation);
      view.updateMatrixWorld();
    }
  }
  function deckCloth(s,c,kit){
    const palette=[0xbd765c,0x758a82,0xc7ad7f,0xa28556,0x837d89,0x925d51,0x9e9b81].map(linear);
    const positions=[],colors=[],indices=[],vertices=[];
    function hanging(name,items){
      positions.length=colors.length=indices.length=vertices.length=0;
      for(const {a,b,depth,color,phase,side,rag} of items){
        const first=vertices.length,across=rag?12:6,down=rag?7:6;
        for(let j=0;j<=down;j++)for(let i=0;i<=across;i++){
          const u=i/across,f=j/down;
          const width=rag?1-.12*f:1-(.71+.16*Math.sin(phase))*f;
          const root=a.clone().lerp(b,.5+(u-.5)*width+.073*f);
          const fray=rag
            ?.093*Math.sin(u*35+phase)+.059*Math.sin(u*71+.9)-.32*Math.exp(-((u-.74)**2)*145)
            :.055*Math.sin(u*29+phase)-.16*Math.exp(-((u-.58)**2)*55);
          const drop=f*(depth+f**3*fray);
          vertices.push({root,drop,u,f,phase,side});
          positions.push(root.x+.015*side,root.y-drop,root.z);
          const shade=rag&&u>.19&&u<.51&&f>.37&&f<.77?.74:1;
          const bleach=(.91+.10*Math.cos(u*26+phase)*Math.sin(f*13+phase))*shade;
          colors.push(color.r*bleach,color.g*bleach,color.b*bleach);
          if(i===across||j===down)continue;
          const p=first+j*(across+1)+i,k=p+across+1;
          indices.push(p,k,p+1,p+1,k,k+1);
        }
      }
      const geo=new THREE.BufferGeometry();
      geo.setAttribute("position",new THREE.Float32BufferAttribute(positions,3).setUsage(THREE.DynamicDrawUsage));
      geo.setAttribute("color",new THREE.Float32BufferAttribute(colors,3));geo.setIndex(indices);geo.computeVertexNormals();
      const cloth=mesh(s.root,geo,new THREE.MeshStandardMaterial({vertexColors:true,side:THREE.DoubleSide,roughness:.91}),name);
      cloth.frustumCulled=false;cloth.receiveShadow=true;cloth.castShadow=!s.mobile;
      return {cloth,vertices:vertices.slice()};
    }

    const bunting=[],rags=[];
    for(const [side,z0,z1,count,h0,h1,phase] of [[-1,-10.35,1.59,11,2.43,2.15,.8],
        [1,-7.20,.25,7,1.98,2.28,2.1],[1,15.72,20.04,5,2.05,1.84,4.2]]){
      const x=side*(roofBounds.half-.075);
      const rope=u=>v(x+side*.10*Math.sin(Math.PI*u),h0+(h1-h0)*u-.64*Math.sin(Math.PI*u),z0+(z1-z0)*u);
      for(const u of [0,1]){
        const p=rope(u);
        c.rod(v(p.x-side*.11,.08,p.z+.035),p.clone().add(v(side*.02,.10,0)),.076,0x6f5645,true);
        c.b.add("blob",0x9c7a56,p.x,p.y+.11,p.z,.096,.089,.092);
      }
      const samples=Array.from({length:20},(_,i)=>rope(i/19));
      duct(c,kit,samples,.019,0x786247,false);
      for(let i=0;i<count;i++){
        const u=(i+.33+.12*Math.sin(i*12.7))/count;
        const w=(.48+.18*Math.sin(i*3.27+phase))/count;
        bunting.push({a:rope(u-w*.48),b:rope(u+w*.52),depth:.43+.18*Math.cos(i*4.6+phase),
          side,color:palette[(i+Math.round(phase)*2)%palette.length],phase:phase+i*.714,rag:false});
      }
    }
    for(const [side,z,length,depth,color,phase] of [[-1,-5.91,2.05,1.18,6,2.1],[-1,2.42,1.55,1.33,5,3.7],
        [1,-3.32,1.67,1.12,1,6.1],[1,15.97,1.61,1.24,2,1.2]]){
      const x=side*(roofBounds.half+.045);
      const a=v(x,.96,z),b=v(x+side*.03,.97,z+length);
      rags.push({a,b,depth,side,color:palette[color],phase,rag:true});
      for(const end of [a,b])c.rod(v(end.x,0,end.z),end,.081,0x675044,true);
      c.rod(a,b,.031,0x906f58,true);
      for(const u of [.085,.51,.91]){
        const tie=a.clone().lerp(b,u);
        c.rod(tie.clone().add(v(-side*.14,.075,.021)),tie.clone().add(v(side*.01,-.11,0)),.028,0xb09a6d,true);
      }
    }
    const outside=[],rig=builder(kit),skins=[];
    s.upperFrame.traverse(o=>{if(o.name==="turretShell")skins.push(o);});
    for(const [side,y0,z0,y1,z1] of [[-1,-9,-9,-26,-20],[1,-18,-22,-29,4],[-1,-23,15,-14,1]]){
      const direction=v(side,0,0);
      const socket=(y,z)=>{
        const hit=outerSkin(skins,v(0,y,z),direction);
        const p=hit?hit.point.clone():v(side*15,y,z);
        const end=p.clone().addScaledVector(direction,1.65);
        rig.rod(p.clone().addScaledVector(direction,-.45),end,.23,iron,true);
        rig.rod(end,p.clone().add(v(0,-1.37,0)),.14,brass);
        return end;
      };
      const a=socket(y0,z0),b=socket(y1,z1);
      const points=[];
      for(let j=0;j<=12;j++){
        const u=j/12,p=a.clone().lerp(b,u),arc=Math.sin(Math.PI*u);
        p.y-=1.08*arc;p.x+=side*1.5*arc;
        if(j>0&&j<12){
          const lip=outerSkin(skins,p,direction);
          if(lip)p.x=side*Math.max(p.x*side,lip.point.x*side+.60);
        }
        points.push(p);
      }
      duct(rig,kit,points,.057,0x75624e,false);
      for(let j=1;j<12;j++)if(j!==8){
        const p=points[j],q=points[j+1];
        outside.push({a:p.clone().lerp(q,.09),b:p.clone().lerp(q,.76),depth:.75+.40*Math.sin(j*2.1)**2,
          side,color:palette[(j+Math.abs(z0))%palette.length],phase:j*.73+z1,rag:false});
      }
    }
    finishSurface(s,rig.b.finish(s.upperFrame,"shoulderSignalLines"));
    const signals=hanging("castleOuterPennants",outside);s.upperFrame.add(signals.cloth);
    return [hanging("castleBunting",bunting),hanging("castleTornCanvas",rags),signals];
  }
  function updateDeckCloth(items,t){
    const gust=.90+.24*Math.sin(t*1.46)+.17*Math.sin(t*.72+2.8);
    for(const {cloth,vertices} of items){
      const p=cloth.geometry.attributes.position;
      for(let i=0;i<p.count;i++){
        const {root,drop,u,f,phase,side}=vertices[i];
        const wave=t*5.1-u*4.2-f*2.48+phase;
        const billow=drop*(.34*gust+.19*Math.sin(wave)+.071*Math.sin(wave*1.8));
        p.setXYZ(i,root.x+side*(.015+Math.max(.015*f,billow)),
          root.y-drop*(.91-.09*gust+.075*Math.sin(wave+.75)),root.z+.14*drop*gust+.068*drop*Math.sin(wave-.5));
      }
      p.needsUpdate=true;cloth.geometry.computeVertexNormals();
    }
  }
  function flagsAndSteam(s,kit,stacks){
    const flags=[];
    const lines=builder(kit),{b}=lines;
    const roofCloth=deckCloth(s,lines,kit);
    for(const [i,[x,y,z]] of [[-18.02,-9.19,-13.3],[-16.7,-4.2,-4.2],[16.03,-2.03,4.22]].entries()){
      const mast=builder(kit),{cyl,b}=mast;
      const mountY=y+lowerDeck-cradleY;
      cyl(wood,x,mountY+1.23,z,.08,2.46);b.add("blob",brass,x,mountY+2.42,z,.11,.14,.11);
      const g=new THREE.PlaneGeometry(1.74,.74,10,4);g.translate(.85,.0,0);
      finishSurface(s,b.finish(s.engineCradle,"balconyFlagSocket"));
      const cloth=mesh(s.engineCradle,g,new THREE.MeshLambertMaterial({color:[0x94685a,0x737b77,0xab966d,0x74638d,0xad6450][i],side:THREE.DoubleSide}),"windPennant");
      cloth.position.set(x,mountY+1.91,z);cloth.rotation.y=-.34;flags.push({cloth,phase:i*1.8});
    }
    finishSurface(s,b.finish(s.root,"castleFlagMastsAndLines"));
    return {flags,roofCloth,exhaust:chimneyPlumes(s,stacks)};
  }
  function update(s){
    const castle=s.castle,t=s.time;
    if(!castle)return;
    const travelled=t*travelSpeed;
    for(const {tile,origin} of castle.tiles)tile.position.z=wrap(origin+travelled+section*1.5,section*3)-section*1.5;
    castle.pasture.clock.value=t;castle.pasture.travel.value=travelled;
    const dt=Math.max(0,Math.min(.10,t-castle.lastTime));castle.lastTime=t;

    // 1. Dynamic Sun/Moon Day-Night + Weather + Season Atmosphere (unhurried 7-min cycle with lingering daylight & dusk)
    const rawTod=castle.forcedTod!=null?castle.forcedTod:wrap(castle.startTod+t/420,1);
    // Gentle non-linear pacing: lingers longer in clear daylight & golden hour, glides smoothly across midnight
    const tod=castle.forcedTod!=null?rawTod:wrap(rawTod-0.028*Math.sin(rawTod*tau*2),1);
    const sunAng=(tod-0.05)*tau;
    const sunElev=Math.sin(sunAng),sunHoriz=Math.cos(sunAng);
    const sx=-Math.max(-68,Math.min(68,sunHoriz*68));
    const sy=Math.max(-18,sunElev*52);
    const sz=18+Math.sin(sunAng*0.5)*16;
    sun.position.set(sx,Math.max(6,sy),sz);
    const nightMix=smooth(-sunElev,-0.06,0.38);
    const goldGlow=Math.exp(-Math.pow((sunElev-0.14)/0.22,2))*(1-nightMix*0.75);
    // Staged passing-weather system (~340s cycle, first ~95s stays clear): clouds gather first, then a brief gentle shower rolls through
    const wxPhase=wrap(Math.max(0,t-60)/340,1);
    const cloudBuild=t<60?0:smooth(wxPhase,0.12,0.24)*(1-smooth(wxPhase,0.44,0.58));
    const showerCore=t<60?0:smooth(wxPhase,0.22,0.30)*(1-smooth(wxPhase,0.39,0.48));
    const seasonCfg=SEASONS[castle.season]||SEASONS.spring;
    const rainAmt=seasonCfg.name==="winter"?0:showerCore*(1-nightMix*0.45);
    const overcast=Math.max(cloudBuild*0.72,rainAmt);
    const birdShadowStrength=smooth(sunElev,.02,.25)*(1-overcast*.78);
    castle.giantBird.update(t,travelled,birdShadowStrength);
    castle.skyGold=goldGlow;

    // Update sky dome, fog, lights & volumetric air pass in harmony
    const skyU=castle.sky.uniforms;
    skyU.moonDirection.value.set(-sx,Math.max(12,-sunElev*48+16),-sz);
    skyU.uGoldGlow.value=goldGlow;
    skyU.uNightMix.value=nightMix;
    const dayZenith=castle._cA.setRGB(0.185,0.324,0.460);
    const goldZenith=castle._cB.setRGB(0.24,0.28,0.44);
    const nightZenith=castle._cC.setRGB(0.032,0.052,0.11);
    skyU.uSkyZenith.value.copy(dayZenith).lerp(goldZenith,goldGlow*0.7).lerp(nightZenith,nightMix);
    const dayHoriz=castle._cA.setRGB(0.53,0.627,0.697);
    const goldHoriz=castle._cB.setRGB(0.88,0.58,0.38);
    const nightHoriz=castle._cC.setRGB(0.09,0.13,0.22);
    skyU.uSkyHorizon.value.copy(dayHoriz).lerp(goldHoriz,goldGlow*0.85).lerp(nightHoriz,nightMix);

    const baseFog=castle._cA.setRGB(seasonCfg.fogTint[0],seasonCfg.fogTint[1],seasonCfg.fogTint[2]);
    const rainFog=castle._cB.setRGB(0.50,0.56,0.58);
    const sunsetFog=castle._cC.setRGB(0.76,0.58,0.48);
    const nightFog=castle._cD.setRGB(0.09,0.13,0.20);
    scene.fog.color.copy(baseFog).lerp(rainFog,overcast*0.48).lerp(sunsetFog,goldGlow*0.65).lerp(nightFog,nightMix*0.88);
    scene.background.copy(scene.fog.color);
    castle.cloudTint.value.setRGB(1,1,1)
      .lerp(castle._cA.setRGB(1.06,0.78,0.58),goldGlow*0.75)
      .lerp(castle._cB.setRGB(0.70,0.74,0.78),overcast*0.42)
      .lerp(castle._cC.setRGB(0.26,0.34,0.48),nightMix*0.85);

    const sunDay=1.27*(1-overcast*0.28);
    sun.intensity=Math.max(0.26,sunDay*(1-nightMix*0.78)+nightMix*0.34);
    sun.color.setHex(0xffdeb7).lerp(castle._cA.setHex(0xffa45b),goldGlow*0.75).lerp(castle._cB.setHex(0x8eb4e6),nightMix*0.92);
    ambient.intensity=0.14*(1-nightMix*0.45)+nightMix*0.09;
    hemi.intensity=0.36*(1-nightMix*0.58)*(1-overcast*0.14)+nightMix*0.15;

    if(s.castleAir?.airMaterial){
      const au=s.castleAir.airMaterial.uniforms;
      au.uFogColor.value.copy(scene.fog.color);
      au.uGoldGlow.value=goldGlow;
      au.uTime.value=t;
      au.uAirDensity.value=(0.25+overcast*0.16+goldGlow*0.09)*(1-nightMix*0.35);
    }

    castle.advanceClouds(t,travelled,1+overcast*0.22);
    if(castle.motes)castle.motes(t);
    if(castle.seasonParticles)castle.seasonParticles.update(t,1+overcast*0.45,nightMix);
    if(castle.rainStreaks)castle.rainStreaks(t,rainAmt);
    if(castle.fireflies){
      // Fireflies only awaken gradually from late dusk into night (never floating half-lit in bright daytime)
      const duskWarm=smooth(goldGlow,0.42,0.92)*(1-smooth(sunElev,0.16,0.34));
      const ffGlow=Math.min(1,nightMix*0.96+duskWarm*0.48);
      castle.fireflies.update(t,dt,ffGlow);
    }
    // Dynamic r187 physical sheen/IBL response on basketball leather following castle day -> alpenglow -> moonlit night
    // Calibrated for flowerCourt.hdr's high-EV daytime float luminance (~0.045-0.065) so orange leather never washes out
    if(typeof matBall!=="undefined"&&matBall&&matBall.sheenColor){
      castle._cA.setHex(0xffd2ad).lerp(castle._cB.setHex(0xffa458),goldGlow*0.78).lerp(castle._cC.setHex(0x88b4e8),nightMix*0.86);
      matBall.sheenColor.copy(castle._cA);
      matBall.envMapIntensity=Math.max(0.028,(0.050+goldGlow*0.020)*(1-nightMix*0.35)*(1-overcast*0.18));
    }
    if(castle.snowPeaks&&castle.snowPeaks.update)castle.snowPeaks.update(nightMix,goldGlow);
    if(castle.lakes)castle.lakes.update(t,seasonCfg.snow,skyU.uSkyZenith.value);
    if(castle.yurts)castle.yurts.update(t,nightMix);
    if(castle.herds)castle.herds.update(t,travelled);
    if(castle.birds)castle.birds(t);
    if(castle.idleWildlife)castle.idleWildlife.update(t,dt);
    if(castle.steamValves)castle.steamValves(t);
    for(const [index,leg] of castle.legs.entries()){
      poseLeg(leg,t);
      const foot=leg.foot.position,lift=foot.y-groundY-.45;
      castle.pasture.contacts[index].set(foot.x,foot.z-.53,2.1+lift*.6,.39*Math.exp(-lift*1.3));
    }
    for(const {gear,direction,offset} of castle.gears)gear.rotation.z=t*.98*direction+offset;

    castle.propeller.rotation.z=t*3.43;
    // Foot loading drives separate damped oscillators. The roof and both hoop anchors remain level.
    for(const part of s.sprung){
      let target=0;
      for(const leg of castle.legs){
        const phase=wrap(t/stepTime+leg.phase,1);
        target+=leg.side*Math.exp(-phase*13)*(leg.z<0?1:.71);
      }
      target=target*.023+.008*Math.sin(t*1.61+part.phase);
      for(let n=0;n<3;n++){
        const k=part.stiffness;
        part.velocity+=(k*(target-part.angle)-1.08*Math.sqrt(k)*part.velocity)*dt/3;
        part.angle+=part.velocity*dt/3;
      }
      part.object.rotation.z=part.rest+part.angle;
    }
    const weight=castle.legs.reduce((sum,leg)=>sum+leg.side*Math.cos(tau*wrap(t/stepTime+leg.phase,1))*(leg.z<0?1:.58),0);
    s.engineCradle.rotation.z=.010*weight;
    s.engineCradle.position.y=cradleY-.16*Math.cos(t/stepTime*tau*2);
    castle.exhaust(t);visit(s,t);
    for(const updateNet of s.chainNets)updateNet();
    updateDeckCloth(castle.roofCloth,t);
    for(const {cloth,phase} of castle.flags){
      const p=cloth.geometry.attributes.position;
      for(let i=0;i<p.count;i++){
        const x=p.getX(i);p.setZ(i,x*.21*Math.sin(t*4.3-x*4.2+phase)+x*.065*Math.sin(t*7.1-x*5.8));
      }
      p.needsUpdate=true;cloth.geometry.computeVertexNormals();
    }
    castle.distance=travelled;
  }
  let birdShadowMask;
  function deckBirdShadowMaterial(mat,shadow){
    if(!birdShadowMask){
      const canvas=document.createElement("canvas");
      canvas.width=512;canvas.height=256;
      const ctx=canvas.getContext("2d");
      ctx.scale(canvas.width,canvas.height);
      ctx.filter="blur(7px)";
      ctx.beginPath();
      ctx.moveTo(.50,.10);
      ctx.bezierCurveTo(.54,.12,.54,.22,.55,.28);
      ctx.bezierCurveTo(.65,.23,.76,.28,.95,.49);
      ctx.bezierCurveTo(.95,.57,.87,.63,.78,.63);
      ctx.lineTo(.79,.60);
      ctx.bezierCurveTo(.68,.65,.62,.67,.555,.59);
      ctx.bezierCurveTo(.552,.67,.562,.77,.57,.89);
      ctx.quadraticCurveTo(.50,.94,.43,.89);
      ctx.bezierCurveTo(.438,.77,.448,.67,.445,.59);
      ctx.bezierCurveTo(.38,.67,.32,.65,.21,.60);
      ctx.lineTo(.22,.63);
      ctx.bezierCurveTo(.13,.63,.05,.57,.05,.49);
      ctx.bezierCurveTo(.24,.28,.35,.23,.45,.28);
      ctx.bezierCurveTo(.46,.22,.46,.12,.50,.10);
      ctx.fill();
      birdShadowMask=new THREE.CanvasTexture(canvas);
    }
    mat.onBeforeCompile=shader=>{
      shader.uniforms.castleBirdFootprint=shadow.footprint;
      shader.uniforms.castleBirdDirection=shadow.direction;
      shader.uniforms.castleBirdShadowMask={value:birdShadowMask};
      shader.vertexShader="varying vec2 castleDeckXZ;\n"+shader.vertexShader.replace("#include <begin_vertex>",`
        #include <begin_vertex>
        castleDeckXZ=transformed.xz;
      `);
      shader.fragmentShader=`
        varying vec2 castleDeckXZ;
        uniform vec4 castleBirdFootprint;
        uniform vec3 castleBirdDirection;
        uniform sampler2D castleBirdShadowMask;
      `+shader.fragmentShader.replace("#include <opaque_fragment>",`
        if(castleBirdDirection.z>0.0){
          vec2 delta=castleDeckXZ-castleBirdFootprint.xy;
          vec2 along=castleBirdDirection.xy;
          vec2 across=vec2(along.y,-along.x);
          vec2 uv=vec2(dot(delta,across),dot(delta,along))/castleBirdFootprint.zw+0.5;
          float shade=texture2D(castleBirdShadowMask,uv).a*castleBirdDirection.z;
          outgoingLight*=mix(vec3(1.0),vec3(0.40,0.48,0.57),shade);
        }
        #include <opaque_fragment>
      `);
    };
  }
  function makeCourtDeck(s,texture,shadow){
    const {half,low,high}=roofBounds;
    // Splintered ends follow the weather edge. The continuous playing surface reaches
    // well past the painted lines before the first opening over the beams.
    const outline=[
      [-half,low],[-7.2,low],[-7.13,low+.16],[-6.55,low+.29],[-6.48,low],[-3.21,low],
      [-2.96,low+.13],[-2.79,low],[half,low],
      [half,-8.0],[half-.18,-7.94],[half-.37,-7.58],[half-.26,-7.25],[half,-7.19],
      [half,4.92],[half-.23,5.11],[half-.21,5.39],[half-.41,5.52],[half-.06,5.91],[half,6.36],
      [half,high],[5.57,high],[5.31,high-.32],[4.90,high-.15],[4.54,high],[-half,high],
      [-half,11.8],[-half+.26,11.62],[-half+.40,11.29],[-half+.13,10.82],[-half,10.69],
      [-half,-.62],[-half+.19,-.71],[-half+.52,-1.12],[-half+.35,-1.42],[-half,-1.51]
    ];
    const shape=new THREE.Shape(outline.map(([x,z])=>new THREE.Vector2(x,-z)));
    const geo=new THREE.ShapeGeometry(shape);geo.rotateX(-Math.PI/2);
    const p=geo.attributes.position,uv=geo.attributes.uv;
    for(let i=0;i<p.count;i++)uv.setXY(i,(p.getX(i)+16)/32,1-(p.getZ(i)-COURT.floorMinZ)/(COURT.floorMaxZ-COURT.floorMinZ));
    const mat=new THREE.MeshStandardMaterial({map:texture,bumpMap:texture,bumpScale:.011,roughness:.87,metalness:0});
    deckBirdShadowMaterial(mat,shadow);
    const deck=mesh(s.root,geo,mat,"castleRoofCourt");deck.receiveShadow=true;deck.castShadow=true;

    // Share cut positions and UVs with the timber painter. Inside the sidelines, cups are millimetres deep.
    const boardPos=[],boardUv=[],boardIndex=[];
    for(const [i,board] of texture.castleBoards.entries()){
      const {x,w,z,next,scarf,slant,bite,chip}=board;
      if(x< -half+.53||x+w>half-.53||z<low+.35||next>high-.35)continue;
      const apron=Math.abs(x+w*.5)>7.6||z<COURT.nearBaseline||next>COURT.farBaseline;
      const warp=(apron?.030:.010)*(.45+.55*Math.sin(i*5.47)**2);
      const base=boardPos.length/3;
      for(const t of [0,.48,1]){
        for(const u of [0,.26,.42,.63,1]){
          const xx=x+.010+u*(w-.020),cut=u===.42?1:0;
          const lo=z+scarf*u-chip*cut+.012,hi=next+slant*u-bite*cut-.012;
          const zz=lo+(hi-lo)*t;
          const lift=warp*(.16+1.3*(u-.4)**2+1.2*(t-.45)**2+.34*t*u);
          boardPos.push(xx,.002+lift,zz);
          boardUv.push((xx+16)/32,1-(zz-COURT.floorMinZ)/(COURT.floorMaxZ-COURT.floorMinZ));
        }
      }
      for(let row=0;row<2;row++)for(let j=0;j<4;j++){
        const k=base+row*5+j;boardIndex.push(k,k+5,k+1,k+1,k+5,k+6);
      }
      for(const edge of [[0,1,2,3,4],[4,9,14],[14,13,12,11,10],[10,5,0]]){
        let last;
        for(const n of edge){
          const k=base+n,low=boardPos.length/3;
          boardPos.push(boardPos[k*3],-.006,boardPos[k*3+2]);boardUv.push(boardUv[k*2],boardUv[k*2+1]);
          if(last)boardIndex.push(last[0],k,low,last[0],low,last[1]);
          last=[k,low];
        }
      }
    }
    const planks=new THREE.BufferGeometry();
    planks.setAttribute("position",new THREE.Float32BufferAttribute(boardPos,3));
    planks.setAttribute("uv",new THREE.Float32BufferAttribute(boardUv,2));planks.setIndex(boardIndex);planks.computeVertexNormals();
    const raised=mesh(s.root,planks,mat,"cuppedRoofTimbers");raised.receiveShadow=true;raised.castShadow=true;
    delete texture.castleBoards;

    const positions=[],colors=[],indices=[];
    const woodTones=[0x87674c,0x735440,0x987557,0x674b3a].map(linear);
    for(const [i,[x,z]] of outline.entries()){
      const [nx,nz]=outline[(i+1)%outline.length],size=Math.hypot(nx-x,nz-z);
      const pieces=Math.ceil(size/.68);
      for(let j=0;j<pieces;j++){
        const u=j/pieces,w=(j+1)/pieces,h=.13+.055*Math.sin(j*9.84+i*11.32)**2;
        const a=v(x+(nx-x)*u,0,z+(nz-z)*u),b=v(x+(nx-x)*w,0,z+(nz-z)*w);
        const color=woodTones[(j+2*i)%woodTones.length],index=positions.length/3;
        for(const p of [a,b,b.clone().add(v(0,-h,0)),a.clone().add(v(0,-h*.92,0))]){
          positions.push(p.x,p.y,p.z);colors.push(color.r,color.g,color.b);
        }
        indices.push(index,index+1,index+2,index,index+2,index+3);
      }
    }
    const sides=new THREE.BufferGeometry();
    sides.setAttribute("position",new THREE.Float32BufferAttribute(positions,3));
    sides.setAttribute("color",new THREE.Float32BufferAttribute(colors,3));sides.setIndex(indices);sides.computeVertexNormals();
    finishSurface(s,mesh(s.root,sides,new THREE.MeshStandardMaterial(),"castleSplinteredDeckEnds"),false,{timber:"horizontal"});
  }
  // Sunlit alpine dandelion seeds / breeze motes drifting past the rooftop & lower air,
  // tying the windy pasture 75m below to the castle court without cluttering gameplay.
  function meadowDriftMotes(s){
    const n=s.mobile?48:92,r=s.r;
    const base=new Float32Array(n*3),pos=new Float32Array(n*3),seed=new Float32Array(n*3);
    for(let i=0;i<n;i++){
      const ring=i<n*.55;
      const x=(r()-.5)*(ring?46:130),y=ring?(-5+r()*16):(-52+r()*46),z=(r()-.5)*(ring?64:140);
      base[i*3]=pos[i*3]=x;base[i*3+1]=pos[i*3+1]=y;base[i*3+2]=pos[i*3+2]=z;
      seed[i*3]=r()*tau;seed[i*3+1]=.45+r()*.75;seed[i*3+2]=ring?1:0;
    }
    const geo=new THREE.BufferGeometry();
    geo.setAttribute("position",new THREE.BufferAttribute(pos,3));
    const canvas=document.createElement("canvas");canvas.width=canvas.height=32;
    const ctx=canvas.getContext("2d");
    const g=ctx.createRadialGradient(16,16,1,16,16,15);
    g.addColorStop(0,"rgba(255,253,232,1)");g.addColorStop(.45,"rgba(242,248,206,.55)");g.addColorStop(1,"rgba(242,248,206,0)");
    ctx.fillStyle=g;ctx.fillRect(0,0,32,32);
    const tex=new THREE.CanvasTexture(canvas);tex.colorSpace=THREE.SRGBColorSpace;
    const mat=new THREE.PointsMaterial({map:tex,size:.23,transparent:true,opacity:.54,depthWrite:false,sizeAttenuation:true,color:0xe9e7ca});
    const pts=new THREE.Points(geo,mat);pts.name="castleMeadowDriftMotes";pts.frustumCulled=false;
    s.root.add(pts);
    return t=>{
      const attr=geo.attributes.position,arr=attr.array;
      for(let i=0;i<n;i++){
        const ph=seed[i*3],spd=seed[i*3+1],ring=seed[i*3+2]>.5;
        const spanX=ring?46:130,spanZ=ring?64:140;
        const x=wrap(base[i*3]+t*2.1*spd+spanX*.5,spanX)-spanX*.5;
        const z=wrap(base[i*3+2]+t*(1.4*spd+travelSpeed*.35)+spanZ*.5,spanZ)-spanZ*.5;
        const y=base[i*3+1]+Math.sin(t*1.15*spd+ph)*1.1+Math.cos(t*.55+ph*1.7)*.55;
        arr[i*3]=x;arr[i*3+1]=y;arr[i*3+2]=z;
      }
      attr.needsUpdate=true;
    };
  }
  // Graceful Miyazaki alpine birds gliding in wide lazy arcs around & ahead of the moving castle.
  function soaringBirds(s){
    const count=s.mobile?5:8,r=s.r;
    const mat=new THREE.MeshBasicMaterial({color:0xfaf6e8,side:THREE.DoubleSide});
    const wingGeo=new THREE.BufferGeometry();
    wingGeo.setAttribute("position",new THREE.Float32BufferAttribute([
      0,0,.42,  .18,.04,-.10,  0,0,-.48,
      0,0,.42,  -.18,.04,-.10, 0,0,-.48
    ],3));
    const leftGeo=new THREE.BufferGeometry();
    leftGeo.setAttribute("position",new THREE.Float32BufferAttribute([
      0,0,.22,  -1.45,.18,-.08,  0,0,-.26,
      -1.45,.18,-.08,  -2.25,.05,-.28,  0,0,-.26
    ],3));
    const rightGeo=new THREE.BufferGeometry();
    rightGeo.setAttribute("position",new THREE.Float32BufferAttribute([
      0,0,.22,  0,0,-.26,  1.45,.18,-.08,
      1.45,.18,-.08,  0,0,-.26,  2.25,.05,-.28
    ],3));
    const flock=[];
    for(let i=0;i<count;i++){
      const g=new THREE.Group();g.name="castleSoaringBird";
      const body=new THREE.Mesh(wingGeo,mat);
      const lW=new THREE.Mesh(leftGeo,mat),rW=new THREE.Mesh(rightGeo,mat);
      g.add(body,lW,rW);
      const sc=.55+r()*.42;g.scale.setScalar(sc);
      s.root.add(g);
      flock.push({
        g,lW,rW,
        cx:(r()-.5)*40,cy:-22+r()*46,cz:(r()-.5)*40,
        rx:44+r()*42,rz:48+r()*48,
        speed:(.11+r()*.08)*(i%2?1:-1),phase:r()*tau,flap:3.6+r()*1.8
      });
    }
    return t=>{
      for(const b of flock){
        const a=t*b.speed+b.phase;
        const x=b.cx+Math.cos(a)*b.rx,z=b.cz+Math.sin(a)*b.rz;
        const y=b.cy+Math.sin(a*2.0+b.phase)*3.8;
        const dx=-Math.sin(a)*b.rx*b.speed,dz=Math.cos(a)*b.rz*b.speed;
        b.g.position.set(x,y,z);
        b.g.rotation.y=Math.atan2(dx,dz);
        b.g.rotation.z=Math.sign(b.speed)*-.22;
        const glide=Math.sin(t*b.flap+b.phase);
        const beat=glide>.35?Math.sin((t*b.flap+b.phase)*2.2)*.48:.12*glide;
        b.lW.rotation.z=beat;b.rW.rotation.z=-beat;
      }
    };
  }
  // Intermittent white pressurized steam puffs venting from side hull boiler valves in stride rhythm.
  function steamValves(s,steamMap){
    const nozzles=[
      {x:-23.5,y:lowerDeck-15.5,z:-4.2,dx:-1.0,dy:.55,dz:-.2,phase:0},
      {x:22.8,y:lowerDeck-11.5,z:-6.8,dx:1.0,dy:.60,dz:.2,phase:.5}
    ];
    const puffs=[];
    for(const nz of nozzles){
      for(let i=0;i<3;i++){
        const sp=new THREE.Sprite(new THREE.SpriteMaterial({map:steamMap,color:0xf6f8fb,transparent:true,depthWrite:false,opacity:0}));
        sp.name="castleValveSteam";s.root.add(sp);
        puffs.push({sp,nz,offset:i*.14});
      }
    }
    return t=>{
      for(const p of puffs){
        const cyc=wrap(t/stepTime+p.nz.phase-p.offset,1);
        const active=cyc<.38?cyc/.38:0;
        if(active<=0){p.sp.material.opacity=0;continue;}
        const grow=1.4+active*5.8;
        p.sp.position.set(
          p.nz.x*cradleScale.x+cradleOffset.x+p.nz.dx*active*6.2,
          cradleY+(p.nz.y-cradleY)*cradleScale.y+p.nz.dy*active*5.4+active*active*2.2,
          p.nz.z*cradleScale.z+cradleOffset.z+p.nz.dz*active*4.0+active*travelSpeed*.55
        );
        p.sp.scale.set(grow,grow*.88,1);
        p.sp.material.opacity=Math.sin(active*Math.PI)*.42;
      }
    };
  }

  // ==================== PHASE B: SNOW PEAKS, ALPINE LAKES, YURTS & HERDS ====================
  function alpineSnowPeaks(s){
    const group=new THREE.Group();group.name="castleAlpineSnowPeaks";
    // Distant painterly alpine massif (r=615..695m) with fragment-level ridged rock/snow carving,
    // broad valley gaps so the painted horizon breathes, and crisp sunlit snow + cobalt glacier shadows.
    const uFogColor={value:new THREE.Color(0xa8b5b6)},uSunDir={value:sun.position},uSunCol={value:new THREE.Color(0xffdeb7)};
    const uNightMix={value:0},uGoldGlow={value:0};
    const peakMat=new THREE.ShaderMaterial({
      uniforms:{uFogColor,uSunDir,uSunCol,uNightMix,uGoldGlow},
      side:THREE.DoubleSide,
      transparent:true,
      depthWrite:true,
      vertexShader:`
        attribute float aElev;
        attribute float aSnow;
        varying vec3 vWorldPos;
        varying vec3 vNormalW;
        varying float vElev;
        varying float vSnow;
        void main(){
          vec4 wp=modelMatrix*vec4(position,1.0);
          vWorldPos=wp.xyz;
          vNormalW=normalize(mat3(modelMatrix)*normal);
          vElev=aElev;
          vSnow=aSnow;
          gl_Position=projectionMatrix*viewMatrix*wp;
        }`,
      fragmentShader:`
        varying vec3 vWorldPos;
        varying vec3 vNormalW;
        varying float vElev;
        varying float vSnow;
        uniform vec3 uFogColor,uSunDir,uSunCol;
        uniform float uNightMix,uGoldGlow;
        float pHash(vec2 p){return fract(sin(dot(p,vec2(127.1,311.7)))*43758.5453);}
        float pNoise(vec2 p){
          vec2 i=floor(p),f=fract(p);f=f*f*(3.0-2.0*f);
          return mix(mix(pHash(i),pHash(i+vec2(1,0)),f.x),mix(pHash(i+vec2(0,1)),pHash(i+vec2(1,1)),f.x),f.y);
        }
        float ridgeFbm(vec2 p){
          float v=0.0,a=0.52;
          for(int i=0;i<4;i++){
            float n=1.0-abs(pNoise(p)*2.0-1.0);
            v+=n*n*a;p=p*2.07+vec2(13.7,7.3);a*=0.5;
          }
          return v;
        }
        void main(){
          // World-anchored alpine strata & ridged glacier gullies (eliminates flat grey low-poly look)
          float az=atan(vWorldPos.x,vWorldPos.z);
          vec2 pUv=vec2(az*42.0,vWorldPos.y*0.048);
          float r0=ridgeFbm(pUv);
          float r1=ridgeFbm(pUv*2.35+vec2(4.2,-2.1));
          float strata=pNoise(vec2(az*18.0,vWorldPos.y*0.14));
          // Perturb normal subtly along ridges for chiseled painterly rock & snow facets
          vec3 N=normalize(vNormalW+vec3((r0-0.5)*0.42,(r1-0.5)*0.22,(r0-r1)*0.42));
          vec3 L=normalize(uSunDir);
          float ndl=dot(N,L);
          float sunFace=smoothstep(-0.18,0.62,ndl);
          // Slope + elevation + gully-driven snowline: crisp white snowfields & wind-scoured rock ribs
          float slopeUp=clamp(N.y,0.0,1.0);
          float snowField=vSnow+smoothstep(0.24,0.78,vElev)*0.26+(r0-0.48)*0.42+(slopeUp-0.45)*0.32;
          float snowMask=smoothstep(0.46,0.66,snowField);
          // Gouache alpine palette: deep slate-blue rock + glacier cerulean shadow + bright sunlit snow
          vec3 rockLit=mix(vec3(0.32,0.38,0.45),vec3(0.46,0.50,0.55),strata);
          vec3 rockShd=mix(vec3(0.16,0.23,0.34),vec3(0.24,0.31,0.43),r1);
          vec3 snowLit=mix(vec3(0.95,0.97,1.00),vec3(1.04,0.84,0.66),uGoldGlow*0.72);
          vec3 snowShd=mix(vec3(0.44,0.59,0.78),vec3(0.54,0.48,0.66),uGoldGlow*0.45);
          vec3 dayCol=mix(mix(rockShd,rockLit,sunFace),mix(snowShd,snowLit,sunFace),snowMask);
          // Sun color + alpenglow rim on upper snow summits
          vec3 sunMult=mix(mix(vec3(1.0),uSunCol*1.08,sunFace*0.65),vec3(0.30,0.40,0.58),uNightMix*0.85);
          vec3 lit=dayCol*sunMult;
          lit+=vec3(0.22,0.11,0.05)*uGoldGlow*snowMask*sunFace*smoothstep(0.42,0.88,vElev);
          // Valley base dissolves seamlessly into horizon fog while upper snow summits remain crisp (no double-grey wash!)
          float baseMist=mix(0.92,0.14,smoothstep(0.06,0.56,vElev));
          baseMist=mix(baseMist,baseMist*0.76,snowMask*0.55);
          vec3 outCol=mix(lit,uFogColor,baseMist);
          // Feather the very bottom skirt so mountains never show a hard seam against rolling pasture
          float alpha=smoothstep(0.0,0.10,vElev);
          gl_FragColor=vec4(outCol,alpha);
        }`
    });
    const rings=[
      // Subtle distant blue-slate foothills bridging the rolling pasture edge into the painted alpine snow peaks
      // (kept low so they never block or compete with the detailed painted snow summits behind them)
      {r:655,segs:s.mobile?96:180,rows:12,baseY:groundY-26,maxH:46,seed:19,snowLine:.78}
    ];
    for(const cfg of rings){
      const pos=[],elev=[],snowAttr=[],idx=[];
      for(let j=0;j<=cfg.rows;j++){
        const vFrac=j/cfg.rows;
        for(let i=0;i<=cfg.segs;i++){
          const uFrac=i/cfg.segs,ang=uFrac*tau;
          // Broad organic range clusters with wide valley passes (no repetitive cone fence)
          const clusterA=Math.exp(-Math.pow(Math.sin((ang-Math.PI*0.92)*0.5),2)*4.2);
          const clusterB=Math.exp(-Math.pow(Math.sin((ang-Math.PI*1.58)*0.5),2)*5.5)*0.82;
          const clusterC=Math.exp(-Math.pow(Math.sin((ang-Math.PI*0.32)*0.5),2)*6.0)*0.74;
          const rangeEnv=Math.max(0.14,Math.min(1.0,clusterA+clusterB+clusterC));
          // Aperiodic multi-harmonic mountain ridgeline
          const h1=1.0-Math.abs(Math.sin(ang*3.0+cfg.seed*0.7));
          const h2=1.0-Math.abs(Math.sin(ang*7.3-cfg.seed*1.3+Math.cos(ang*2.0)*0.6));
          const h3=1.0-Math.abs(Math.sin(ang*15.7+cfg.seed*2.1));
          const h4=1.0-Math.abs(Math.sin(ang*31.0-cfg.seed*0.9));
          const ridge=Math.pow(h1*0.42+h2*0.30+h3*0.18+h4*0.10,1.42);
          const peakH=cfg.maxH*(0.16+0.84*ridge)*rangeEnv;
          const spur=Math.sin(ang*23.0+cfg.seed+vFrac*2.2)*Math.sin(vFrac*Math.PI);
          const radialIn=vFrac*vFrac*(42+ridge*46)+spur*10.0;
          const rr=cfg.r-radialIn;
          const y=cfg.baseY+peakH*Math.pow(vFrac,1.06)+spur*4.2;
          pos.push(Math.sin(ang)*rr,y,Math.cos(ang)*rr);
          const gullySnow=(spur<0?-spur*0.18:0);
          const snowAmt=smooth(vFrac+ridge*0.16+gullySnow,cfg.snowLine-0.08,cfg.snowLine+0.14);
          elev.push(vFrac*rangeEnv);
          snowAttr.push(snowAmt);
        }
      }
      const strideRow=cfg.segs+1;
      for(let j=0;j<cfg.rows;j++){
        for(let i=0;i<cfg.segs;i++){
          const a=j*strideRow+i,b=a+1,d=(j+1)*strideRow+i,e=d+1;
          idx.push(a,d,b,b,d,e);
        }
      }
      const geo=new THREE.BufferGeometry();
      geo.setAttribute("position",new THREE.Float32BufferAttribute(pos,3));
      geo.setAttribute("aElev",new THREE.Float32BufferAttribute(elev,1));
      geo.setAttribute("aSnow",new THREE.Float32BufferAttribute(snowAttr,1));
      geo.setIndex(idx);geo.computeVertexNormals();
      const m=mesh(group,geo,peakMat,"castleSnowMassif");
      m.frustumCulled=false;
    }
    s.root.add(group);
    return {
      group,
      update(nightMix,goldGlow){
        uFogColor.value.copy(scene.fog.color);
        uSunCol.value.copy(sun.color);
        uNightMix.value=nightMix;
        uGoldGlow.value=goldGlow;
      }
    };
  }

  function alpineLakes(s,tiles,shared){
    const uTime={value:0},uFogColor={value:new THREE.Color(0xa8b5b6)},uSkyTop={value:new THREE.Color(0x4c7999)},uIceCover={value:0};
    const waterMat=new THREE.ShaderMaterial({
      uniforms:{uTime,uFogColor,uSkyTop,uIceCover,sunDirection:{value:sun.position},passingCloud:{value:s.passingCloud},giantBirdShadow:shared.giantBirdShadow,pastureTravel:shared.travel},
      transparent:true,depthWrite:true,
      vertexShader:`varying vec3 vWorld;varying vec2 vUv;void main(){vUv=uv;vec4 wp=modelMatrix*vec4(position,1.0);vWorld=wp.xyz;gl_Position=projectionMatrix*viewMatrix*wp;}`,
      fragmentShader:`
        varying vec3 vWorld;varying vec2 vUv;
        uniform float uTime,uIceCover,pastureTravel;
        uniform vec3 uFogColor,uSkyTop,sunDirection;
        ${pastureAtmosphereGLSL}
        void main(){
          vec2 p=vWorld.xz*0.095;
          // Multi-frequency coherent wave normals (zero diagonal sine grid artifacts)
          float n1=pFbm(p+vec2(uTime*0.22,-uTime*0.14));
          float n2=pFbm(p*2.15-vec2(uTime*0.18,uTime*0.25));
          vec3 N=normalize(vec3((n1-0.5)*0.24+(n2-0.5)*0.14,1.0,(n2-0.5)*0.24-(n1-0.5)*0.14));
          vec3 V=normalize(cameraPosition-vWorld);
          float fres=pow(1.0-max(0.0,dot(N,V)),3.2);
          vec3 deepCol=vec3(0.11,0.27,0.34);
          vec3 shallowCol=vec3(0.20,0.44,0.46);
          float edge=length((vUv-0.5)*2.0);
          vec3 water=mix(deepCol,shallowCol,smoothstep(0.55,1.0,edge));
          vec3 refl=mix(uSkyTop,vec3(0.86,0.90,0.93),0.32+0.28*n1);
          water=mix(water,refl,clamp(0.24+fres*0.66,0.0,0.90));
          // Sun sparkle
          vec3 H=normalize(normalize(sunDirection)+V);
          float spec=pow(max(0.0,dot(N,H)),64.0)*(1.0-uIceCover*0.65);
          water+=vec3(1.0,0.94,0.80)*spec*0.55;
          // Synchronized cloud & giant bird shadows over the lake
          float cSh=sampleCloudShadow(vec2(vWorld.x,vWorld.z-pastureTravel),uTime);
          water*=mix(vec3(1.0),vec3(0.54,0.68,0.78),cSh*0.72);
          // Winter crystalline glacial ice freeze
          vec3 iceCol=mix(vec3(0.66,0.77,0.85),vec3(0.84,0.90,0.95),n2);
          water=mix(water,iceCol,uIceCover*0.86);
          float fogD=length(cameraPosition-vWorld);
          float fAmt=smoothstep(15.0,475.0,fogD);
          water=mix(water,uFogColor,fAmt*0.92);
          float alpha=1.0-smoothstep(0.84,1.0,edge);
          gl_FragColor=vec4(water,alpha*0.96);
        }`
    });
    const shoreMat=new THREE.MeshLambertMaterial({color:0xa89b82});
    function lakeShape(rx,rz,seed){
      const sh=new THREE.Shape(),pts=28;
      for(let i=0;i<=pts;i++){
        const a=(i/pts)*tau;
        const wobble=1+0.18*Math.sin(a*3+seed)+0.11*Math.cos(a*5-seed*1.7)+0.06*Math.sin(a*7+seed*2.3);
        const x=Math.cos(a)*rx*wobble,y=Math.sin(a)*rz*wobble;
        if(i===0)sh.moveTo(x,y);else sh.lineTo(x,y);
      }
      const geo=new THREE.ShapeGeometry(sh);geo.rotateX(-Math.PI/2);
      // Normalize UVs to 0..1 across bounding box
      geo.computeBoundingBox();const bb=geo.boundingBox,uv=geo.attributes.uv,pos=geo.attributes.position;
      for(let i=0;i<pos.count;i++){
        uv.setXY(i,(pos.getX(i)-bb.min.x)/(bb.max.x-bb.min.x),(pos.getZ(i)-bb.min.z)/(bb.max.z-bb.min.z));
      }
      return geo;
    }
    const specs=[
      {x:-118,z:-52,rx:34,rz:54,seed:1.3},
      {x:132,z:68,rx:38,rz:48,seed:4.1}
    ];
    for(const {tile} of tiles){
      for(const sp of specs){
        const y=heightAt(sp.x,sp.z)-0.35;
        const rimGeo=lakeShape(sp.rx*1.10,sp.rz*1.08,sp.seed);
        const rim=mesh(tile,rimGeo,shoreMat,"castleAlpineLakeShore");
        rim.position.set(sp.x,y-0.18,sp.z);
        const wGeo=lakeShape(sp.rx,sp.rz,sp.seed);
        const w=mesh(tile,wGeo,waterMat,"castleAlpineLakeWater");
        w.position.set(sp.x,y+0.12,sp.z);
      }
    }
    return {
      update(t,iceCover,skyTop){
        uTime.value=t;uIceCover.value=iceCover;
        uFogColor.value.copy(scene.fog.color);
        if(skyTop)uSkyTop.value.copy(skyTop);
      }
    };
  }

  function nomadYurts(s,tiles,steamMap){
    // Authentic Mongol Ger (yurt): cylindrical felt wall + LatheGeometry ribbed dome + toono crown + crimson trim + doorway + chimney smoke
    const feltMat=new THREE.MeshLambertMaterial({color:0xe8e1cf});
    const trimMat=new THREE.MeshLambertMaterial({color:0x9e342b});
    const woodMat=new THREE.MeshLambertMaterial({color:0x5e3b24});
    const hearthMat=new THREE.MeshBasicMaterial({color:0xffb85c});
    const wallGeo=new THREE.CylinderGeometry(3.8,3.95,2.2,18);
    const bandGeo=new THREE.CylinderGeometry(3.92,3.98,0.28,18);
    const roofPts=[new THREE.Vector2(4.05,0),new THREE.Vector2(3.15,0.68),new THREE.Vector2(1.75,1.28),new THREE.Vector2(0.75,1.58),new THREE.Vector2(0.68,1.72),new THREE.Vector2(0.02,1.66)];
    const roofGeo=new THREE.LatheGeometry(roofPts,18);
    const crownGeo=new THREE.TorusGeometry(0.72,0.10,6,14);crownGeo.rotateX(Math.PI/2);
    const doorFrameGeo=new THREE.BoxGeometry(1.18,1.65,0.36);
    const doorGlowGeo=new THREE.PlaneGeometry(0.86,1.38);
    const smokes=[];
    const spots=[
      {x:-82,z:-78,sc:1.05,rot:0.4},{x:-96,z:-64,sc:0.92,rot:0.8},{x:-74,z:-62,sc:0.86,rot:-0.2}
    ];
    for(const {tile} of tiles){
      for(const sp of spots){
        const g=new THREE.Group();g.name="castleNomadYurt";
        const y=heightAt(sp.x,sp.z)-0.25;
        g.position.set(sp.x,y,sp.z);g.rotation.y=sp.rot;g.scale.setScalar(sp.sc);
        const wall=new THREE.Mesh(wallGeo,feltMat);wall.position.y=1.1;g.add(wall);
        const band=new THREE.Mesh(bandGeo,trimMat);band.position.y=2.05;g.add(band);
        const roof=new THREE.Mesh(roofGeo,feltMat);roof.position.y=2.18;g.add(roof);
        const crown=new THREE.Mesh(crownGeo,trimMat);crown.position.y=3.86;g.add(crown);
        const door=new THREE.Mesh(doorFrameGeo,woodMat);door.position.set(0,0.84,3.82);g.add(door);
        const glow=new THREE.Mesh(doorGlowGeo,hearthMat);glow.position.set(0,0.84,4.02);g.add(glow);
        // Gentle curling hearth smoke above toono
        if(!s.mobile||sp.sc>0.98){
          for(let k=0;k<2;k++){
            const sm=new THREE.Sprite(new THREE.SpriteMaterial({map:steamMap,color:0xeef2f5,transparent:true,depthWrite:false,opacity:0.24}));
            sm.position.set(0,4.2+k*2.4,0);sm.scale.set(1.6+k*1.2,1.6+k*1.2,1);
            g.add(sm);smokes.push({sm,phase:sp.x*0.17+k*0.5});
          }
        }
        tile.add(g);
      }
    }
    return {
      update(t,nightMix){
        hearthMat.color.setRGB(1.0,0.68+0.12*nightMix,0.28+0.12*nightMix);
        for(const p of smokes){
          const cyc=wrap(t*0.24+p.phase,1);
          p.sm.position.set(cyc*2.8,4.1+cyc*5.8,cyc*1.2);
          const sc=1.4+cyc*3.2;p.sm.scale.set(sc,sc,1);
          p.sm.material.opacity=Math.sin(cyc*Math.PI)*(0.22+nightMix*0.12);
        }
      }
    };
  }

  function pastureHerds(s,tiles,steamMap){
    // 1. Grazing cattle & sheep clusters placed on scrolling pasture tiles (InstancedMesh)
    const buildAnimalGeo=(bodyLen,bodyRad,legH,headOff,headR)=>{
      const parts=[];
      const torso=new THREE.CylinderGeometry(bodyRad*0.92,bodyRad,bodyLen,8);torso.rotateX(Math.PI/2);torso.translate(0,legH+bodyRad*0.75,0);parts.push(torso);
      const head=new THREE.SphereGeometry(headR,7,6);head.scale(0.85,0.9,1.25);head.translate(0,legH+bodyRad*0.9+headOff[1],bodyLen*0.5+headOff[0]);parts.push(head);
      const legGeo=new THREE.CylinderGeometry(bodyRad*0.16,bodyRad*0.13,legH,5);
      for(const [lx,lz] of [[-bodyRad*0.45,bodyLen*0.32],[bodyRad*0.45,bodyLen*0.32],[-bodyRad*0.45,-bodyLen*0.32],[bodyRad*0.45,-bodyLen*0.32]]){
        const l=legGeo.clone();l.translate(lx,legH*0.5,lz);parts.push(l);
      }
      legGeo.dispose();
      const pos=[],norm=[],idx=[];let vOff=0;
      for(const g of parts){
        const ng=g.index?g.toNonIndexed():g;
        const p=ng.attributes.position,n=ng.attributes.normal;
        for(let i=0;i<p.count;i++){pos.push(p.getX(i),p.getY(i),p.getZ(i));norm.push(n.getX(i),n.getY(i),n.getZ(i));idx.push(vOff++);}
        g.dispose();if(ng!==g)ng.dispose();
      }
      const out=new THREE.BufferGeometry();
      out.setAttribute("position",new THREE.Float32BufferAttribute(pos,3));
      out.setAttribute("normal",new THREE.Float32BufferAttribute(norm,3));
      out.setIndex(idx);return out;
    };
    const sheepGeo=buildAnimalGeo(1.05,0.36,0.52,[0.24,-0.06],0.24);
    const cowGeo=buildAnimalGeo(2.05,0.56,0.92,[0.42,0.08],0.38);
    const sheepMat=new THREE.MeshLambertMaterial({color:0xebe5d5});
    const cowMat=new THREE.MeshLambertMaterial({color:0xffffff});
    const cowColors=[0x4d3426,0x785137,0x2a2422,0x8f6b4a,0xd8cfc2].map(linear);
    const dummy=new THREE.Object3D(),r=s.r;
    const sheepPerTile=s.mobile?18:34,cowsPerTile=s.mobile?10:18;
    const featuredCows=[];
    for(const {tile} of tiles){
      const shInst=new THREE.InstancedMesh(sheepGeo,sheepMat,sheepPerTile);shInst.name="castleGrazingSheep";
      for(let i=0;i<sheepPerTile;i++){
        const side=i%2===0?-1:1;
        const cx=side*(56+((i*17)%44)),cz=((i*37)%240)-120;
        const x=cx+(r()-0.5)*16,z=cz+(r()-0.5)*16;
        dummy.position.set(x,heightAt(x,z)-0.08,z);
        dummy.rotation.set(0,r()*tau,0);
        dummy.scale.setScalar(0.88+r()*0.28);
        dummy.updateMatrix();shInst.setMatrixAt(i,dummy.matrix);
      }
      shInst.instanceMatrix.needsUpdate=true;tile.add(shInst);

      const cwInst=new THREE.InstancedMesh(cowGeo,cowMat,cowsPerTile);cwInst.name="castleGrazingCattle";
      for(let i=0;i<cowsPerTile;i++){
        const side=i%2===0?1:-1;
        const x=side*(64+r()*55),z=(r()-0.5)*260;
        dummy.position.set(x,heightAt(x,z)-0.1,z);
        dummy.rotation.set(0,r()*tau,0);
        dummy.scale.setScalar(0.90+r()*0.26);
        dummy.updateMatrix();cwInst.setMatrixAt(i,dummy.matrix);
        cwInst.setColorAt(i,cowColors[i%cowColors.length]);
        if(i===0){
          featuredCows.push({tile,batch:cwInst,index:i,x:52,z:z*.60});
        }
      }
      cwInst.instanceMatrix.needsUpdate=true;if(cwInst.instanceColor)cwInst.instanceColor.needsUpdate=true;
      tile.add(cwInst);
    }

    // 2. Galloping wild horse herd racing across the pasture alongside the moving castle!
    const horseCount=s.mobile?8:14;
    const horseCoats=[0x6b3d24,0x402719,0x99653c,0xd8d2c7,0x2b2421,0x854d2b];
    const hBodyGeo=new THREE.CylinderGeometry(0.46,0.50,2.15,8);hBodyGeo.rotateX(Math.PI/2);
    const hNeckGeo=new THREE.CylinderGeometry(0.22,0.32,1.05,7);
    const hHeadGeo=new THREE.BoxGeometry(0.32,0.36,0.72);
    const hLegGeo=new THREE.CylinderGeometry(0.11,0.08,1.18,6);hLegGeo.translate(0,-0.59,0);
    const hTailGeo=new THREE.CylinderGeometry(0.08,0.03,0.95,5);hTailGeo.translate(0,-0.46,0);
    const horses=[];
    for(let i=0;i<horseCount;i++){
      const g=new THREE.Group();g.name="castleGallopingHorse";
      const coat=new THREE.MeshLambertMaterial({color:horseCoats[i%horseCoats.length]});
      const body=new THREE.Mesh(hBodyGeo,coat);body.position.y=1.42;g.add(body);
      const neck=new THREE.Group();neck.position.set(0,1.62,0.95);
      const nk=new THREE.Mesh(hNeckGeo,coat);nk.rotation.x=0.58;nk.position.set(0,0.36,0.22);neck.add(nk);
      const hd=new THREE.Mesh(hHeadGeo,coat);hd.position.set(0,0.76,0.54);hd.rotation.x=0.35;neck.add(hd);
      g.add(neck);
      const fl=new THREE.Mesh(hLegGeo,coat);fl.position.set(-0.24,1.24,0.76);
      const fr=new THREE.Mesh(hLegGeo,coat);fr.position.set(0.24,1.24,0.76);
      const bl=new THREE.Mesh(hLegGeo,coat);bl.position.set(-0.24,1.24,-0.78);
      const br=new THREE.Mesh(hLegGeo,coat);br.position.set(0.24,1.24,-0.78);
      const tail=new THREE.Mesh(hTailGeo,coat);tail.position.set(0,1.52,-1.06);tail.rotation.x=-0.55;
      g.add(fl,fr,bl,br,tail);
      const sc=0.92+r()*0.22;g.scale.setScalar(sc);
      const dust=new THREE.Sprite(new THREE.SpriteMaterial({map:steamMap,color:0xc9b484,transparent:true,depthWrite:false,opacity:0.25}));
      dust.scale.set(2.4,1.5,1);dust.position.set(0,0.45,-1.25);g.add(dust);
      s.root.add(g);
      const side=i<horseCount/2?-1:1;
      horses.push({
        g,neck,fl,fr,bl,br,tail,dust,
        baseX:side*(46+r()*36),baseZ:(r()-0.5)*170,
        speed:6.2+r()*3.4,phase:r()*tau,sway:3.5+r()*4.5
      });
    }
    loadVenueWildlife(s,"cow","pastureCow",featuredCows,(cow,model,mixer,actions)=>{
      model.position.set(cow.x,heightAt(cow.x,cow.z)-.035,cow.z);
      model.rotation.y=1.2+featuredCows.indexOf(cow)*.65;
      model.scale.setScalar(1.12);
      cow.tile.add(model);
      dummy.scale.setScalar(0);dummy.updateMatrix();
      cow.batch.setMatrixAt(cow.index,dummy.matrix);
      cow.batch.instanceMatrix.needsUpdate=true;
      cow.action=actions.Graze.play();
      cow.action.time=featuredCows.indexOf(cow)*.9;
      cow.mixer=mixer;
    });
    const leaders=horses.filter((_,index)=>index%(horseCount/2)<(s.mobile?1:2));
    loadVenueWildlife(s,"horse","pastureHorse",leaders,(horse,model,mixer,actions)=>{
      for(const part of horse.g.children)if(part!==horse.dust)part.visible=false;
      horse.g.add(model);
      const gallop=actions.Gallop.play();
      gallop.time=horse.phase*gallop.getClip().duration/tau;
      gallop.timeScale=horse.speed/8;
      horse.mixer=mixer;
    });
    let previousTime;
    return {
      update(t,travelled){
        const dt=previousTime==null?0:Math.max(0,Math.min(.08,t-previousTime));
        previousTime=t;
        for(const cow of featuredCows)cow.mixer?.update(dt);
        for(const h of horses){
          // Horses gallop forward (-Z, overtaking/pacing the moving castle across the steppe)
          const z=wrap(h.baseZ-t*h.speed+travelled*0.65+145,290)-145;
          const x=h.baseX+Math.sin(t*0.32+h.phase)*h.sway;
          const y=heightAt(x,z-travelled);
          const cyc=t*11.5+h.phase;
          const bounce=Math.abs(Math.sin(cyc))*0.24;
          h.g.position.set(x,y+(h.mixer?0:bounce),z);
          h.g.rotation.y=Math.PI+Math.cos(t*0.32+h.phase)*0.12;
          h.g.rotation.x=h.mixer?0:Math.sin(cyc)*0.09;
          h.mixer?.update(dt);
          h.neck.rotation.x=-0.12+Math.sin(cyc-0.6)*0.16;
          h.fl.rotation.x=Math.sin(cyc)*0.68;
          h.fr.rotation.x=Math.sin(cyc+0.55)*0.68;
          h.bl.rotation.x=-Math.sin(cyc+0.25)*0.65;
          h.br.rotation.x=-Math.sin(cyc+0.80)*0.65;
          h.tail.rotation.x=-0.55+Math.sin(cyc*1.2)*0.22;
          h.dust.material.opacity=0.14+0.16*Math.max(0,Math.sin(cyc));
          h.dust.scale.set(2.1+0.9*Math.sin(cyc),1.3+0.5*Math.sin(cyc),1);
        }
      }
    };
  }

  // ==================== PHASE C: SEASONS, WEATHER, DAY-NIGHT, DANDELIONS & FIREFLIES ====================
  const SEASONS={
    spring:{name:"spring",tint:[1.06,1.09,0.96],snow:0,particle:"dandelion",fogTint:[0.66,0.72,0.73]},
    summer:{name:"summer",tint:[0.97,1.04,0.95],snow:0,particle:"dandelion",fogTint:[0.65,0.71,0.72]},
    autumn:{name:"autumn",tint:[1.26,0.98,0.64],snow:0,particle:"leaves",fogTint:[0.74,0.69,0.62]},
    winter:{name:"winter",tint:[0.86,0.91,0.98],snow:0.92,particle:"snow",fogTint:[0.72,0.77,0.82]}
  };
  const SEASON_KEYS=["spring","summer","autumn","winter"];

  function createSeasonParticles(s,seasonKey){
    const r=s.r,cfg=SEASONS[seasonKey]||SEASONS.spring;
    const isSnow=cfg.particle==="snow",isLeaves=cfg.particle==="leaves";
    const count=s.mobile?(isSnow?110:70):(isSnow?220:145);
    const base=new Float32Array(count*3),pos=new Float32Array(count*3),seed=new Float32Array(count*4);
    for(let i=0;i<count;i++){
      const x=(r()-0.5)*58,y=-6+r()*26,z=(r()-0.5)*68;
      base[i*3]=pos[i*3]=x;base[i*3+1]=pos[i*3+1]=y;base[i*3+2]=pos[i*3+2]=z;
      seed[i*4]=r()*tau;seed[i*4+1]=0.55+r()*0.85;seed[i*4+2]=0.4+r()*0.9;seed[i*4+3]=r();
    }
    const geo=new THREE.BufferGeometry();
    geo.setAttribute("position",new THREE.BufferAttribute(pos,3));
    const canvas=document.createElement("canvas");canvas.width=canvas.height=48;
    const ctx=canvas.getContext("2d");
    if(isSnow){
      const g=ctx.createRadialGradient(24,24,2,24,24,20);
      g.addColorStop(0,"rgba(255,255,255,1)");g.addColorStop(0.55,"rgba(235,245,255,0.72)");g.addColorStop(1,"rgba(235,245,255,0)");
      ctx.fillStyle=g;ctx.fillRect(0,0,48,48);
    }else if(isLeaves){
      ctx.save();ctx.translate(24,24);ctx.rotate(0.4);
      ctx.fillStyle="rgba(225,126,44,0.95)";
      ctx.beginPath();ctx.ellipse(0,0,15,8,0,0,tau);ctx.fill();
      ctx.strokeStyle="rgba(165,68,24,0.85)";ctx.lineWidth=2;ctx.beginPath();ctx.moveTo(-14,0);ctx.lineTo(14,0);ctx.stroke();
      ctx.restore();
    }else{
      // Delicate dandelion parachute fluff (core seed + radiating silky filaments)
      const g=ctx.createRadialGradient(24,24,1,24,24,20);
      g.addColorStop(0,"rgba(255,252,230,1)");g.addColorStop(0.32,"rgba(255,250,224,0.68)");g.addColorStop(1,"rgba(255,250,224,0)");
      ctx.fillStyle=g;ctx.fillRect(0,0,48,48);
      ctx.strokeStyle="rgba(255,253,240,0.65)";ctx.lineWidth=1.2;
      for(let a=0;a<10;a++){
        const ang=(a/10)*tau;
        ctx.beginPath();ctx.moveTo(24,24);ctx.lineTo(24+Math.cos(ang)*17,24+Math.sin(ang)*17);ctx.stroke();
      }
    }
    const tex=new THREE.CanvasTexture(canvas);tex.colorSpace=THREE.SRGBColorSpace;
    const mat=new THREE.PointsMaterial({
      map:tex,size:isSnow?0.34:(isLeaves?0.48:0.42),
      transparent:true,opacity:isSnow?0.82:0.78,depthWrite:false,sizeAttenuation:true,
      color:isLeaves?0xf0a64c:(isSnow?0xf2f8ff:0xfffbe6)
    });
    const pts=new THREE.Points(geo,mat);pts.name="castleSeasonParticles";pts.frustumCulled=false;
    s.root.add(pts);
    return {
      pts,mat,
      update(t,windMult,nightMix=0){
        const baseOp=isSnow?0.82:0.78;
        mat.opacity=isSnow?baseOp*(1-nightMix*0.22):baseOp*(1-nightMix*0.68);
        const arr=geo.attributes.position.array;
        for(let i=0;i<count;i++){
          const ph=seed[i*4],spd=seed[i*4+1],fall=seed[i*4+2];
          const x=wrap(base[i*3]+t*(isSnow?1.6:2.6)*spd*windMult+Math.sin(t*1.2+ph)*1.6+29,58)-29;
          const z=wrap(base[i*3+2]+t*(1.8*spd+travelSpeed*0.32)+34,68)-34;
          const fallRate=isSnow?2.1*fall:(isLeaves?1.5*fall:0.25*fall);
          const y=wrap(base[i*3+1]-t*fallRate+Math.sin(t*1.4+ph)*(isSnow?0.4:1.3)+6,26)-6;
          arr[i*3]=x;arr[i*3+1]=y;arr[i*3+2]=z;
        }
        geo.attributes.position.needsUpdate=true;
      }
    };
  }

  // Bioluminescent fireflies around the castle hoop & court: progressive count ramp, independent slow breathing blink & languid drift!
  function castleFireflies(s){
    const count=s.mobile?36:72,r=s.r;
    const pos=new Float32Array(count*3),vel=new Float32Array(count*3),home=new Float32Array(count*3),ph=new Float32Array(count*3);
    const aThreshold=new Float32Array(count),aBlink=new Float32Array(count*2),aSize=new Float32Array(count),aTint=new Float32Array(count);
    for(let i=0;i<count;i++){
      const nearHoop=i<count*0.54;
      const hx=nearHoop?(r()-0.5)*7.8:(r()-0.5)*22;
      const hy=nearHoop?(1.3+r()*3.5):(0.7+r()*5.4);
      const hz=nearHoop?(-8.0+(r()-0.5)*6.8):((r()-0.5)*24);
      home[i*3]=pos[i*3]=hx;home[i*3+1]=pos[i*3+1]=hy;home[i*3+2]=pos[i*3+2]=hz;
      // Slow, gentle meander frequencies (no frantic buzzing!)
      ph[i*3]=r()*tau;ph[i*3+1]=0.22+r()*0.26;ph[i*3+2]=r()*tau;
      // Staggered awakening threshold: a few pioneers appear first at dusk, then waves awaken progressively as night deepens
      const rank=(i+r()*0.6)/count;
      aThreshold[i]=0.04+Math.pow(rank,1.35)*0.86;
      // Independent slow bioluminescent breathing (3.8s..7.6s period per firefly)
      aBlink[i*2]=r()*tau;
      aBlink[i*2+1]=0.82+r()*0.82;
      aSize[i]=0.68+r()*0.78;
      aTint[i]=r();
    }
    const geo=new THREE.BufferGeometry();
    geo.setAttribute("position",new THREE.BufferAttribute(pos,3));
    geo.setAttribute("aThreshold",new THREE.BufferAttribute(aThreshold,1));
    geo.setAttribute("aBlink",new THREE.BufferAttribute(aBlink,2));
    geo.setAttribute("aSize",new THREE.BufferAttribute(aSize,1));
    geo.setAttribute("aTint",new THREE.BufferAttribute(aTint,1));
    const uTime={value:0},uGlow={value:0},uPr={value:Math.min(2,window.devicePixelRatio||1)};
    const mat=new THREE.ShaderMaterial({
      uniforms:{uTime,uGlow,uPr},
      transparent:true,depthWrite:false,blending:THREE.AdditiveBlending,
      vertexShader:`
        attribute float aThreshold;
        attribute vec2 aBlink;
        attribute float aSize;
        attribute float aTint;
        uniform float uTime,uGlow,uPr;
        varying float vAlpha;
        varying float vTint;
        void main(){
          // Progressive emergence: each firefly smoothly wakes only once dusk/night passes its threshold
          float wake=smoothstep(aThreshold,min(1.0,aThreshold+0.16),uGlow);
          // Independent slow breathing glow with natural dark rest intervals
          float breath=0.5+0.5*sin(uTime*aBlink.y+aBlink.x);
          float pulse=0.14+0.86*pow(breath,2.4);
          vAlpha=wake*pulse;
          vTint=aTint;
          vec4 mv=modelViewMatrix*vec4(position,1.0);
          float pxSize=(34.0*aSize*(0.76+0.42*pulse)*uPr)/max(1.8,-mv.z);
          gl_PointSize=vAlpha>0.01?clamp(pxSize,2.0,30.0):0.0;
          gl_Position=projectionMatrix*mv;
        }`,
      fragmentShader:`
        varying float vAlpha;
        varying float vTint;
        void main(){
          if(vAlpha<0.01)discard;
          vec2 d=gl_PointCoord-0.5;
          float r2=dot(d,d);
          if(r2>0.25)discard;
          float core=exp(-r2*22.0);
          float halo=exp(-r2*6.2)*0.68;
          // Distinct warm chartreuse-gold bioluminescence so fireflies never blend into white dust/dandelions
          vec3 col=mix(vec3(0.72,1.0,0.22),vec3(1.0,0.86,0.26),vTint);
          col=mix(col,vec3(1.0,0.98,0.68),core*0.58);
          gl_FragColor=vec4(col,(core+halo)*vAlpha*0.95);
        }`
    });
    const pts=new THREE.Points(geo,mat);pts.name="castleInteractiveFireflies";pts.frustumCulled=false;
    s.root.add(pts);
    const hoopGlow=new THREE.PointLight(0xd9ff70,0,14,1.8);
    hoopGlow.position.set(0,3.2,-7.9);s.root.add(hoopGlow);
    return {
      update(t,dt,glowStrength){
        uTime.value=t;uGlow.value=glowStrength;
        pts.visible=glowStrength>0.03;
        hoopGlow.intensity=glowStrength*glowStrength*0.72*(0.88+0.12*Math.sin(t*1.1));
        if(!pts.visible)return;
        const arr=geo.attributes.position.array;
        const hasBall=typeof BALL!=="undefined"&&BALL&&BALL.active&&BALL.pos;
        const bx=hasBall?BALL.pos.x:999,by=hasBall?BALL.pos.y:999,bz=hasBall?BALL.pos.z:999;
        for(let i=0;i<count;i++){
          const p0=ph[i*3],f1=ph[i*3+1],p2=ph[i*3+2];
          // Languid, floaty night-air drift (slow multi-harmonic curve)
          const tx=home[i*3]+Math.sin(t*0.28*f1+p0)*1.15+Math.cos(t*0.16+p2)*0.45;
          const ty=home[i*3+1]+Math.sin(t*0.36*f1+p0*1.3)*0.46;
          const tz=home[i*3+2]+Math.cos(t*0.24*f1+p2)*1.15;
          let vx=vel[i*3]+(tx-arr[i*3])*0.72*dt;
          let vy=vel[i*3+1]+(ty-arr[i*3+1])*0.72*dt;
          let vz=vel[i*3+2]+(tz-arr[i*3+2])*0.72*dt;
          // Basketball wake shockwave scatters fireflies organically like ink-in-water
          if(hasBall){
            const dx=arr[i*3]-bx,dy=arr[i*3+1]-by,dz=arr[i*3+2]-bz;
            const d2=dx*dx+dy*dy+dz*dz;
            if(d2<6.25&&d2>0.001){
              const inv=1/Math.sqrt(d2),push=(1-Math.sqrt(d2)/2.5)*10.5*dt;
              vx+=dx*inv*push;vy+=(dy*inv+0.32)*push;vz+=dz*inv*push;
            }
          }
          const damp=Math.exp(-dt*1.9);
          vel[i*3]=vx*damp;vel[i*3+1]=vy*damp;vel[i*3+2]=vz*damp;
          arr[i*3]+=vel[i*3]*dt;arr[i*3+1]+=vel[i*3+1]*dt;arr[i*3+2]+=vel[i*3+2]*dt;
        }
        geo.attributes.position.needsUpdate=true;
      }
    };
  }

  function createRainStreaks(s){
    const count=s.mobile?90:180,r=s.r;
    const pos=new Float32Array(count*6),base=new Float32Array(count*3);
    for(let i=0;i<count;i++){
      base[i*3]=(r()-0.5)*36;base[i*3+1]=r()*20;base[i*3+2]=(r()-0.5)*42;
    }
    const geo=new THREE.BufferGeometry();geo.setAttribute("position",new THREE.BufferAttribute(pos,3));
    const mat=new THREE.LineBasicMaterial({color:0xc9d9e6,transparent:true,opacity:0,depthWrite:false});
    const lines=new THREE.LineSegments(geo,mat);lines.name="castlePassingRain";lines.frustumCulled=false;
    s.root.add(lines);
    return (t,rainAmt)=>{
      lines.visible=rainAmt>0.04;
      if(!lines.visible)return;
      mat.opacity=rainAmt*0.36;
      const arr=geo.attributes.position.array;
      for(let i=0;i<count;i++){
        const x=base[i*3],z=base[i*3+2];
        const y=wrap(base[i*3+1]-t*24,20);
        arr[i*6]=x;arr[i*6+1]=y;arr[i*6+2]=z;
        arr[i*6+3]=x-0.35;arr[i*6+4]=y-1.35;arr[i*6+5]=z+0.22;
      }
      geo.attributes.position.needsUpdate=true;
    };
  }

  // ==================== PHASE D: IDLE PERCHING BIRDS/BUTTERFLIES & COLOSSAL SKY BIRD ====================
  function idlePerchWildlife(s){
    const r=s.r;
    // Curated perch anchors on the rim, backboard top, stanchion arm & court sidelines
    const perches=[
      new THREE.Vector3(0.27,3.08,-7.76),
      new THREE.Vector3(-0.27,3.08,-7.76),
      new THREE.Vector3(0.54,4.03,-8.56),
      new THREE.Vector3(-0.56,4.03,-8.56),
      new THREE.Vector3(0.0,3.48,-9.28),
      new THREE.Vector3(-3.1,0.06,-2.2),
      new THREE.Vector3(3.3,0.06,-1.4),
      new THREE.Vector3(2.1,0.06,2.2)
    ];
    const critters=[];
    const birdBodyGeo=new THREE.SphereGeometry(0.11,8,6);birdBodyGeo.scale(0.85,0.9,1.35);
    const birdHeadGeo=new THREE.SphereGeometry(0.075,7,6);
    const beakGeo=new THREE.ConeGeometry(0.025,0.09,5);beakGeo.rotateX(Math.PI/2);
    const birdWingGeo=new THREE.PlaneGeometry(0.24,0.12);
    const bfWingGeo=new THREE.PlaneGeometry(0.14,0.16);
    const birdPalettes=[0x4d88c4,0xe0a23b,0xd45b4a];
    const bfPalettes=[0xff9d2e,0x5ec8ff,0xffe46b,0xf7a8d8];
    const count=s.mobile?4:6;
    for(let i=0;i<count;i++){
      const isBird=i<Math.ceil(count*0.5);
      const g=new THREE.Group();g.name=isBird?"castleIdleBird":"castleIdleButterfly";
      let lW,rW,head=null;
      if(isBird){
        const mat=new THREE.MeshLambertMaterial({color:birdPalettes[i%birdPalettes.length]});
        const belly=new THREE.MeshLambertMaterial({color:0xf4efe2});
        const body=new THREE.Mesh(birdBodyGeo,mat);body.position.y=0.11;g.add(body);
        head=new THREE.Mesh(birdHeadGeo,belly);head.position.set(0,0.20,0.11);
        const beak=new THREE.Mesh(beakGeo,new THREE.MeshLambertMaterial({color:0xf0b23a}));beak.position.set(0,0,0.08);head.add(beak);
        g.add(head);
        const wMat=new THREE.MeshLambertMaterial({color:birdPalettes[i%birdPalettes.length],side:THREE.DoubleSide});
        lW=new THREE.Mesh(birdWingGeo,wMat);lW.position.set(-0.11,0.13,0);
        rW=new THREE.Mesh(birdWingGeo,wMat);rW.position.set(0.11,0.13,0);
        g.add(lW,rW);
      }else{
        const wMat=new THREE.MeshBasicMaterial({color:bfPalettes[i%bfPalettes.length],side:THREE.DoubleSide});
        lW=new THREE.Mesh(bfWingGeo,wMat);lW.geometry=bfWingGeo.clone();lW.geometry.translate(-0.07,0,0);
        rW=new THREE.Mesh(bfWingGeo,wMat);rW.geometry=bfWingGeo.clone();rW.geometry.translate(0.07,0,0);
        g.add(lW,rW);
      }
      const skyHome=new THREE.Vector3((r()-0.5)*36,8+r()*12,(r()-0.5)*36-6);
      g.position.copy(skyHome);
      s.root.add(g);
      critters.push({
        g,lW,rW,head,isBird,skyHome,
        perch:perches[i%perches.length].clone(),
        state:"sky", // "sky" | "landing" | "perched" | "fleeing"
        prog:0,delay:3.2+i*1.35,phase:r()*tau,
        startPos:skyHome.clone(),fleeDir:new THREE.Vector3((r()-0.5)*2,1.2,(r()-0.5)*2).normalize()
      });
    }
    let idleSec=0,lastPx=0,lastPz=0;
    return {
      update(t,dt){
        const px=(typeof P!=="undefined"&&P?.pos)?P.pos.x:0;
        const pz=(typeof P!=="undefined"&&P?.pos)?P.pos.z:0;
        const moved=Math.hypot(px-lastPx,pz-lastPz)>0.025;
        lastPx=px;lastPz=pz;
        const busy=(typeof G!=="undefined"&&G&&(G.charging||G.moving))||(typeof BALL!=="undefined"&&BALL&&BALL.active)||(typeof P!=="undefined"&&P&&(P.walking||P.jump>0.04))||moved;
        if(busy)idleSec=0;else idleSec+=dt;
        for(const c of critters){
          if(busy&&(c.state==="landing"||c.state==="perched")){
            c.state="fleeing";c.prog=0;c.startPos.copy(c.g.position);
            c.fleeDir.set((Math.sin(t*7+c.phase))*1.3,1.25+Math.abs(Math.cos(c.phase))*0.7,(Math.cos(t*5+c.phase))*1.3).normalize();
          }
          if(c.state==="sky"){
            const ang=t*(c.isBird?0.42:0.65)+c.phase;
            const ox=c.skyHome.x+Math.cos(ang)*(c.isBird?9:4.5);
            const oz=c.skyHome.z+Math.sin(ang)*(c.isBird?9:4.5);
            const oy=c.skyHome.y+Math.sin(ang*2.1)*1.4;
            c.g.position.set(ox,oy,oz);
            c.g.rotation.y=Math.atan2(-Math.sin(ang),Math.cos(ang));
            const fl=Math.sin(t*(c.isBird?13:18)+c.phase)*(c.isBird?0.75:0.95);
            c.lW.rotation.z=fl;c.rW.rotation.z=-fl;
            if(idleSec>c.delay){
              c.state="landing";c.prog=0;c.startPos.copy(c.g.position);
            }
          }else if(c.state==="landing"){
            c.prog=Math.min(1,c.prog+dt*0.42);
            const k=smooth(c.prog,0,1);
            c.g.position.lerpVectors(c.startPos,c.perch,k);
            c.g.position.y+=Math.sin(k*Math.PI)*(c.isBird?2.4:1.5);
            c.g.rotation.y=Math.atan2(c.perch.x-c.startPos.x,c.perch.z-c.startPos.z);
            const fl=Math.sin(t*(c.isBird?16:20)+c.phase)*(c.isBird?0.85:0.95)*(1-k*0.6);
            c.lW.rotation.z=fl;c.rW.rotation.z=-fl;
            if(c.prog>=1){c.state="perched";c.prog=0;}
          }else if(c.state==="perched"){
            c.g.position.copy(c.perch);
            if(c.isBird){
              c.g.position.y+=Math.max(0,Math.sin(t*5+c.phase)-0.85)*0.4;
              c.lW.rotation.z=0.25;c.rW.rotation.z=-0.25;
              if(c.head)c.head.rotation.y=Math.sin(t*2.4+c.phase)*0.45;
            }else{
              const slowFlap=0.35+0.55*Math.abs(Math.sin(t*3.2+c.phase));
              c.lW.rotation.z=slowFlap;c.rW.rotation.z=-slowFlap;
            }
          }else if(c.state==="fleeing"){
            c.prog=Math.min(1,c.prog+dt*0.85);
            c.g.position.copy(c.startPos).addScaledVector(c.fleeDir,c.prog*18);
            c.g.rotation.y=Math.atan2(c.fleeDir.x,c.fleeDir.z);
            const fl=Math.sin(t*24+c.phase)*1.05;
            c.lW.rotation.z=fl;c.rW.rotation.z=-fl;
            if(c.prog>=1){c.state="sky";c.prog=0;}
          }
        }
      }
    };
  }

  // Colossal Ghibli Sky Bird: 66m wingspan gliding overhead, casting a giant sweeping eclipse shadow across court & valley!
  function giantSkyBird(s,pastureShared){
    const g=new THREE.Group();g.name="castleColossalSkyBird";
    const bodyMat=new THREE.MeshLambertMaterial({color:0xf3eee0});
    const wingMat=new THREE.MeshLambertMaterial({color:0xe8dec8,side:THREE.DoubleSide});
    const tipMat=new THREE.MeshLambertMaterial({color:0x46525e,side:THREE.DoubleSide});
    const bodyGeo=new THREE.ConeGeometry(2.6,18,10);bodyGeo.rotateX(Math.PI/2);
    const body=new THREE.Mesh(bodyGeo,bodyMat);g.add(body);
    const tailGeo=new THREE.PlaneGeometry(5.5,14);tailGeo.rotateX(-Math.PI/2);tailGeo.translate(0,0,-12.5);
    g.add(new THREE.Mesh(tailGeo,tipMat));
    const makeWing=side=>{
      const wg=new THREE.Group();
      const inner=new THREE.BufferGeometry();
      inner.setAttribute("position",new THREE.Float32BufferAttribute([
        0,0,4.5,  side*18,1.2,2.2,  0,0,-4.5,
        side*18,1.2,2.2,  side*18,0.6,-5.8,  0,0,-4.5
      ],3));
      inner.computeVertexNormals();
      wg.add(new THREE.Mesh(inner,wingMat));
      const outer=new THREE.BufferGeometry();
      outer.setAttribute("position",new THREE.Float32BufferAttribute([
        side*18,1.2,2.2,  side*33,-0.8,-1.8,  side*18,0.6,-5.8,
        side*33,-0.8,-1.8,  side*30,-1.4,-7.4,  side*18,0.6,-5.8
      ],3));
      outer.computeVertexNormals();
      wg.add(new THREE.Mesh(outer,tipMat));
      return wg;
    };
    const lWing=makeWing(-1),rWing=makeWing(1);
    g.add(lWing,rWing);
    g.frustumCulled=false;g.visible=false;
    s.root.add(g);
    const cycleDur=58,passDur=18,firstAt=14;
    const sweepX=460,sweepZ=120,heading=Math.atan2(sweepX,sweepZ);
    const flightSeed=Math.floor(Math.random()*0x7fffffff);
    const deckShadow={
      footprint:{value:new THREE.Vector4(0,0,1,1)},
      direction:{value:new THREE.Vector3(Math.sin(heading),Math.cos(heading),0)}
    };
    return {
      g,deckShadow,
      update(t,travelled,sunStrength){
        const elapsed=t-firstAt;
        const phase=wrap(elapsed,cycleDur);
        if(elapsed<0||phase>passDur){
          g.visible=false;
          deckShadow.direction.value.z=0;
          pastureShared.giantBirdShadow.value.w=0;
          return;
        }
        g.visible=true;
        const u=phase/passDur;
        const fade=Math.sin(u*Math.PI);
        // Sample once per pass index, independent of the gameplay random stream or frame rate.
        const pass=Math.floor(elapsed/cycleDur);
        const altitude=pastureNoise(pass,0,1024,flightSeed);
        const crossingHeight=THREE.MathUtils.lerp(48,92,altitude);
        const by=crossingHeight+Math.sin(u*tau)*7;
        const sy=Math.max(12,sun.position.y);
        const sunX=sun.position.x/sy,sunZ=sun.position.z/sy;
        const centered=u-.5;
        const crossing=centered*(.54+1.84*centered*centered);
        const bx=crossing*sweepX+sunX*crossingHeight;
        const bz=COURT.midZ+crossing*sweepZ+sunZ*crossingHeight;
        g.position.set(bx,by,bz);
        g.rotation.y=heading;
        const flap=Math.sin(t*1.55)*0.28;
        lWing.rotation.z=flap;rWing.rotation.z=-flap;
        const groundDrop=by-groundY;
        const width=THREE.MathUtils.lerp(64,40,altitude)*Math.cos(flap);
        const length=THREE.MathUtils.lerp(48,33,altitude);
        pastureShared.giantBirdShadow.value.set(bx-sunX*groundDrop,bz-travelled-sunZ*groundDrop,width*.93,.88*fade*sunStrength);
        const deckX=bx-sunX*by,deckZ=bz-sunZ*by;
        const direction=deckShadow.direction.value;
        const spanX=(width*Math.abs(direction.y)+length*Math.abs(direction.x))*.5;
        deckShadow.footprint.value.set(deckX,deckZ,width,length);
        direction.z=Math.abs(deckX)<roofBounds.half+spanX?fade*sunStrength:0;
      }
    };
  }

  let _activeCastleState=null;
  let _preferredSeason=null;

  function build(s,batch,supports,deckTexture){
    const kit=primitives(batch);
    const pasture=makeTerrain(s,kit),{advance:advanceClouds,sky,cloudTint,steamMap}=atmosphere(s);
    s.castleAir=createCastleAir(s);
    const seasonKey=_preferredSeason||SEASON_KEYS[Math.floor(Math.random()*SEASON_KEYS.length)];
    const seasonCfg=SEASONS[seasonKey]||SEASONS.spring;
    pasture.shared.seasonTint.value.set(seasonCfg.tint[0],seasonCfg.tint[1],seasonCfg.tint[2]);
    pasture.shared.snowCover.value=seasonCfg.snow;
    const snowPeaks=alpineSnowPeaks(s);
    const lakes=alpineLakes(s,pasture.tiles,pasture.shared);
    const yurts=nomadYurts(s,pasture.tiles,steamMap);
    const herds=pastureHerds(s,pasture.tiles,steamMap);
    const seasonParticles=createSeasonParticles(s,seasonKey);
    const fireflies=castleFireflies(s);
    const rainStreaks=createRainStreaks(s);
    const idleWildlife=idlePerchWildlife(s);
    const giantBird=giantSkyBird(s,pasture.shared);
    const motes=meadowDriftMotes(s),birds=soaringBirds(s),valves=steamValves(s,steamMap);
    s.sprung=[];
    const rimLight=new THREE.DirectionalLight(0x8faecc,.23);
    rimLight.position.set(45,12,9);
    s.root.add(rimLight,rimLight.target);
    s.reflection=window.AIBACharacterShading?.getVenueEnv("flowerCourt");
    s.atlas=new THREE.TextureLoader().load("assets/castle/salvaged-surfaces.webp");
    s.atlas.anisotropy=Math.min(8,renderer.capabilities.getMaxAnisotropy());
    const stacks=makeHull(s,kit);upperWorks(s,kit);
    sternWing(s,kit,-1);sternWing(s,kit,1);
    makeCourtDeck(s,deckTexture,giantBird.deckShadow);hoops(s,kit,supports);
    const legs=makeLegs(s,kit);
    for(const leg of legs){
      leg.dust=new THREE.Sprite(new THREE.SpriteMaterial({map:steamMap,color:0xc2ad6f,depthWrite:false,opacity:0}));
      leg.dust.name="stepDust";s.root.add(leg.dust);
    }
    s.castle={
      pasture,advanceClouds,sky,cloudTint,snowPeaks,lakes,yurts,herds,
      season:seasonKey,seasonParticles,fireflies,rainStreaks,idleWildlife,giantBird,
      startTod:0.22,forcedTod:null,skyGold:0,
      _cA:new THREE.Color(),_cB:new THREE.Color(),_cC:new THREE.Color(),_cD:new THREE.Color(),
      motes,birds,steamValves:valves,tiles:pasture.tiles,legs,
      gears:gears(s,kit),...flagsAndSteam(s,kit,stacks),propeller:sternPropeller(s,kit),
      visitor:turnipVisitor(s,kit),lastTime:s.time,distance:0
    };
    _activeCastleState=s;
    kit.dispose();update(s);
  }
  function overview(pos,look,aspect,time=0){
    const scale=aspect<1?Math.min(1.8,1+(1-aspect)*.98):1;
    const azimuth=.98+Math.sin(time*.079)*.34;
    // Heroic Miyazaki low-angle framing: foreground rolling pasture, lakes, yurts & galloping horses below, towering castle & snow peaks above.
    pos.set(-Math.cos(azimuth)*84*scale,-49.2+3.2*scale,COURT.midZ-Math.sin(azimuth)*96*scale);
    look.set(3.5,-28.2,0);
  }
  function intro(endPos,endLook,done){
    if(matchMedia("(prefers-reduced-motion: reduce)").matches){glideTo(endPos,endLook,1.15,done);return;}
    const start=new THREE.Vector3(),focus=new THREE.Vector3();
    overview(start,focus,camera.aspect);
    const baseFov=typeof fovForAspect==="function"?fovForAspect(camera.aspect||1):62;
    const dollyBack=endPos.clone().add(v(0,0.45,4.2));
    const arc=new THREE.CatmullRomCurve3([start,v(-45,23,-16),v(-21,18,2),dollyBack,endPos.clone()]);
    rig.pos.copy(start);rig.look.copy(focus);camSnap=true;G.moving=true;G.glideCam=true;
    tween(4.8,k=>{
      if(currentScenePreset!=="walkingCastle"||G.state!=="cinematic"){
        if(typeof releaseCameraFov==="function")releaseCameraFov("castleDolly");
        return;
      }
      arc.getPoint(k,rig.pos);rig.look.copy(focus).lerp(endLook,smooth(k,.18,1));
      // Signature Hitchcock Dolly Zoom: swoop wide (baseFov+6), compress telephoto (42 deg) on approach so snow peaks loom, then breathe back to gameplay FOV!
      if(typeof requestCameraFov==="function"){
        const wide=baseFov+6,tele=Math.min(44,baseFov-18);
        const zoomIn=smooth(k,0.42,0.82),settle=smooth(k,0.82,1.0);
        const fov=THREE.MathUtils.lerp(THREE.MathUtils.lerp(wide,tele,zoomIn),baseFov,settle);
        requestCameraFov("castleDolly",fov,26);
      }
    },()=>{
      if(typeof releaseCameraFov==="function")releaseCameraFov("castleDolly");
      if(currentScenePreset!=="walkingCastle"||G.state!=="cinematic")return;
      G.moving=false;G.glideCam=false;done();
    });
  }
  function setSeason(name){
    if(!SEASONS[name])return false;
    _preferredSeason=name;
    const s=_activeCastleState;
    if(s?.castle){
      const cfg=SEASONS[name];
      s.castle.season=name;
      s.castle.pasture.shared.seasonTint.value.set(cfg.tint[0],cfg.tint[1],cfg.tint[2]);
      s.castle.pasture.shared.snowCover.value=cfg.snow;
      if(s.castle.seasonParticles?.pts){s.root.remove(s.castle.seasonParticles.pts);}
      s.castle.seasonParticles=createSeasonParticles(s,name);
      update(s);
    }
    return true;
  }
  function setTimeOfDay(tod){
    const s=_activeCastleState;
    if(s?.castle){
      s.castle.forcedTod=tod==null?null:wrap(Number(tod),1);
      update(s);
      return true;
    }
    return false;
  }
  global.AIBAWalkingCastle=Object.freeze({build,update,overview,intro,setSeason,setTimeOfDay,renderWithDeckMotion});
})(window);
