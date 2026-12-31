let editor, baseline, submitted, currentKey, busy=false, ready=false, activeTool='Rect', history={hasUndo:false,hasRedo:false};
let origImageSize=null, shownImageSize=null, activeSelectionIds=[], copiedAnnotations=[], pasteStep=0, statusTimer, sliderPreAnnotations=null;
const buttons=[...document.querySelectorAll('header button,#subToolbar button')];
const shapeMeta={Rect:{label:'矩形',icon:'#i-rect'},Ellipse:{label:'椭圆',icon:'#i-ellipse'},Line:{label:'直线',icon:'#i-line'},Polygon:{label:'三角形',icon:'#i-polygon'}};
let lastShapeTool='Rect';
const drawingTools=new Set(['Pen','Arrow','Rect','Ellipse','Polygon','Line']);
const fillTools=new Set(['Rect','Ellipse','Polygon']);
const drawingStyle={stroke:'#d64c46',strokeWidth:4,fillMode:'hollow',cornerRadius:0,opacity:1};
const textStyle={fontFamily:'Microsoft YaHei',fontSize:24,fontStyle:'normal',fill:'#d64c46',lineHeight:1.2,
  letterSpacing:0,align:'left',opacity:1,shadowOffsetX:0,shadowOffsetY:0,shadowBlur:0,shadowColor:'#000000',shadowOpacity:1};
let textSession,textSelection,textPointer,canvasStage,textRequest=0,textCommit=Promise.resolve();
let textResize,textBoundsFrame,eraseDrag=null,erasePreviewFrame=null,erasePreviewMap=new Map();
const mosaicStyle={mode:'brush',effect:'pixelate',size:2};
const mosaicPresets={1:{block:5,blur:5,brush:12},2:{block:8,blur:8,brush:22},3:{block:13,blur:13,brush:36}};
let mosaicSourceCache=null,mosaicDrag=null,mosaicPointerDown=false,mosaicStartSeq=0,mosaicCommit=Promise.resolve();
let toolSession,ocrBusy=false;
const operationTools={Crop:'裁剪',Rotate:'旋转',Resize:'调整尺寸',Brightness:'调色',Filters:'滤镜',Image:'插入图片'};
const operationFields=['annotations','adjustments','resize','finetunes','finetunesProps','filter',
  'pastDesignStates','futureDesignStates','hasUndo','hasRedo','isResetted','haveNotSavedChanges'];
const status=document.getElementById('status');
const stateKey=state=>JSON.stringify([state.annotations,state.adjustments,state.resize,state.finetunes,state.finetunesProps,state.filter],(key,value)=>typeof value==='function'?value.toString():value instanceof HTMLImageElement?value.src:value);
const send=message=>window.chrome.webview.postMessage(message);
const showStatus=(text,error=false)=>{clearTimeout(statusTimer);status.textContent=text;status.classList.toggle('error',error);};
const flashStatus=text=>{showStatus(text);statusTimer=setTimeout(()=>{if(status.textContent===text)showStatus('');},1800);};
const toolTabs={Pen:'Annotate',Arrow:'Annotate',Text:'Annotate',Mosaic:'Annotate',Erase:'Annotate',Rect:'Annotate',Ellipse:'Annotate',Polygon:'Annotate',Line:'Annotate',Image:'Annotate',Crop:'Adjust',Rotate:'Adjust',Resize:'Resize',Brightness:'Finetune',Filters:'Filters'};
const nextFrame=()=>new Promise(resolve=>requestAnimationFrame(resolve));
const clickNative=selector=>document.querySelector(selector)?.click();
const readState=()=>new Promise(resolve=>editor.updateState(state=>{resolve(state);return {};}));
async function changeHistory(redo){
  await finishText();
  await mosaicCommit;
  textSelection=null;
  clickNative(redo?'.FIE_topbar-redo-button':'.FIE_topbar-undo-button');
}

function syncButtons(){
  buttons.forEach(button=>button.disabled=busy||!ready);
  document.getElementById('undo').disabled=busy||!ready||!history.hasUndo;
  document.getElementById('redo').disabled=busy||!ready||!history.hasRedo;
  document.getElementById('style').disabled=busy||!ready||activeTool==='Text'||activeTool==='Mosaic'||document.body.dataset.mode!=='annotate';
  document.body.dataset.drawing=String(drawingTools.has(activeTool));
  document.body.dataset.text=String(activeTool==='Text');
  document.body.dataset.imageTool=String(activeTool==='Image');
  const inAnnotate=drawingTools.has(activeTool)||activeTool==='Text';
  document.getElementById('drawingStyle').hidden=!inAnnotate||!!toolSession;
  document.getElementById('mosaicStyle').hidden=activeTool!=='Mosaic'||!!toolSession;
  const showAdvanced=document.body.dataset.options==='true'&&drawingTools.has(activeTool)&&!toolSession;
  document.getElementById('advancedStyleBar').hidden=!showAdvanced;
  document.getElementById('fillControl').hidden=!fillTools.has(activeTool);
  document.getElementById('radiusControl').hidden=activeTool!=='Rect';
  document.getElementById('subToolbar').hidden=document.getElementById('drawingStyle').hidden&&document.getElementById('mosaicStyle').hidden&&document.getElementById('toolNavigation').hidden;
  document.querySelector('.preset-widths').hidden=activeTool==='Text';
  document.querySelector('.text-style').hidden=activeTool!=='Text';
  const hasSelection=!!(textSelection||activeSelectionIds.length>0);
  document.getElementById('selectionActions').hidden=!hasSelection||!inAnnotate||!!toolSession;
  document.getElementById('cropRatios').hidden=activeTool!=='Crop';
  document.getElementById('rotateActions').hidden=activeTool!=='Rotate';
  document.getElementById('resizeActions').hidden=activeTool!=='Resize';
  document.getElementById('imageActions').hidden=activeTool!=='Image';
  paintTextBounds();
}
const rotaterIconPath=new Path2D('M20 12a8 8 0 1 1-2.34-5.66M20 4.5v4.5h-4.5');
function endRotateCursor(){document.body.classList.remove('rotating-annotation');}
function styleRotaterHandle(){
  const tr=canvasStage?.findOne('#FIE_nodes-transformer');
  const rot=tr?.findOne('.rotater');
  if(!rot)return;
  if(typeof tr.rotateAnchorCursor==='function'&&tr.rotateAnchorCursor()!=='grab')tr.rotateAnchorCursor('grab');
  if(rot._picksnapStyled)return;
  rot._picksnapStyled=true;
  rot.sceneFunc(function(ctx,shape){
    const cx=shape.width()/2,cy=shape.height()/2,r=10;
    const dark=document.documentElement.dataset.theme==='dark';
    const accent=shape.stroke()||(dark?'#6fa3dc':'#3b6eb5');
    ctx.save();
    ctx.translate(cx,cy);
    ctx.beginPath();ctx.arc(0,0,r,0,Math.PI*2);
    ctx.fillStyle=dark?'#23262b':'#ffffff';
    ctx.fill();
    ctx.lineWidth=1.5;ctx.strokeStyle=accent;ctx.stroke();
    ctx.scale(0.54,0.54);
    ctx.translate(-12,-12);
    ctx.lineWidth=2.6;ctx.lineCap='round';ctx.lineJoin='round';
    ctx.strokeStyle=accent;
    ctx.stroke(rotaterIconPath);
    ctx.restore();
  });
  rot.hitFunc(function(ctx,shape){
    ctx.beginPath();
    ctx.arc(shape.width()/2,shape.height()/2,13,0,Math.PI*2);
    ctx.closePath();
    ctx.fillStrokeShape(shape);
  });
  rot.off('.picksnap');
  rot.on('mousedown.picksnap touchstart.picksnap',()=>document.body.classList.add('rotating-annotation'));
  tr.off('transformend.picksnap');
  tr.on('transformend.picksnap',endRotateCursor);
  tr.getLayer()?.batchDraw();
}
function syncDrawingStyle(state){
  const selected=activeTool==='Text'&&textSelection?state?.annotations?.[textSelection]:state?.selectionsIds?.length===1?state?.annotations?.[state.selectionsIds[0]]:null;
  if(activeTool==='Image'&&selected?.name==='Image'){
    const t=Math.max(0,Math.min(95,Math.round((1-(selected.opacity??1))*100)));
    document.getElementById('imageOpacityRange').value=String(t);
    document.getElementById('imageOpacityValue').textContent=t+'%';
  }
  const style=selected&&drawingTools.has(selected.name)?selected:drawingStyle;
  if(selected?.name==='Text'&&!textSession)Object.assign(textStyle,{fontSize:selected.fontSize,fill:selected.fill,fontStyle:selected.fontStyle||'normal'});
  document.querySelectorAll('[data-color]').forEach(button=>button.setAttribute('aria-pressed',String(button.dataset.color===(activeTool==='Text'?textStyle.fill:style.stroke))));
  document.querySelectorAll('[data-width]').forEach(button=>button.setAttribute('aria-pressed',String(Number(button.dataset.width)===style.strokeWidth)));
  document.querySelectorAll('[data-size]').forEach(button=>button.setAttribute('aria-pressed',String(Number(button.dataset.size)===textStyle.fontSize)));
  const boldBtn=document.getElementById('textBold');
  if(boldBtn)boldBtn.setAttribute('aria-pressed',String((textStyle.fontStyle||'').includes('bold')));
  const isSolid=selected?Boolean(selected.fill&&selected.fill!=='transparent'):drawingStyle.fillMode==='solid';
  document.getElementById('fillHollow').setAttribute('aria-pressed',String(!isSolid));
  document.getElementById('fillSolid').setAttribute('aria-pressed',String(isSolid));
  const radius=Math.round(selected?.cornerRadius??drawingStyle.cornerRadius??0);
  document.getElementById('radiusRange').value=String(radius);
  document.getElementById('radiusValue').textContent=radius+' px';
  const transparency=Math.max(0,Math.min(95,Math.round((1-(selected?.opacity??drawingStyle.opacity??1))*100)));
  document.getElementById('opacityRange').value=String(transparency);
  document.getElementById('opacityValue').textContent=transparency+'%';
  styleRotaterHandle();
}
function colorLuminance(hex){
  if(typeof hex!=='string'||!/^#[0-9a-f]{6}$/i.test(hex))return 128;
  const r=parseInt(hex.slice(1,3),16),g=parseInt(hex.slice(3,5),16),b=parseInt(hex.slice(5,7),16);
  return 0.299*r+0.587*g+0.114*b;
}
function samplePointDark(stagePoint){
  try{
    const layer=canvasStage?.findOne('#FIE_design-layer');
    const canvas=layer?.getCanvas()?._canvas;
    if(!canvas)return document.documentElement.dataset.theme==='dark';
    const dpr=layer.getCanvas().getPixelRatio()||1;
    const cx=Math.round(stagePoint.x*dpr),cy=Math.round(stagePoint.y*dpr);
    const half=Math.max(4,Math.round(7*dpr));
    const sx=Math.max(0,cx-half),sy=Math.max(0,cy-half);
    const sw=Math.min(canvas.width-sx,half*2+1),sh=Math.min(canvas.height-sy,half*2+1);
    if(sw<=0||sh<=0)return document.documentElement.dataset.theme==='dark';
    const data=canvas.getContext('2d',{willReadFrequently:true}).getImageData(sx,sy,sw,sh).data;
    let sum=0,count=0;
    const step=Math.max(1,Math.floor((sw*sh)/64))*4;
    for(let i=0;i<data.length;i+=step){
      if(data[i+3]<30)continue;
      sum+=0.299*data[i]+0.587*data[i+1]+0.114*data[i+2];
      count++;
    }
    if(!count)return document.documentElement.dataset.theme==='dark';
    return (sum/count)<128;
  }catch{return document.documentElement.dataset.theme==='dark';}
}
function resolveTextSurface(isDarkBg,inkHex){
  const lum=colorLuminance(inkHex);
  if(lum>210)return 'dark';
  if(lum<50)return 'light';
  return isDarkBg?'dark':'light';
}
function updateTextStyle(change){
  Object.assign(textStyle,change);syncDrawingStyle();
  if(textSession){
    Object.assign(textSession.style,change);
    textSession.input.dataset.surface=resolveTextSurface(textSession.darkBg,textSession.style.fill);
    resizeTextInput();textSession.input.focus({preventScroll:true});
    send({action:'dirty',value:!!textSession.input.value.trim()||currentKey!==baseline});return;
  }
  editor.updateState(state=>{
    const id=textSelection;
    const annotation=state.annotations[id];
    if(annotation?.name!=='Text')return {};
    const next={...annotation,...change};
    const ctx=document.createElement('canvas').getContext('2d');
    const fw=(next.fontStyle||'').includes('bold')?'bold':'normal';
    const fi=(next.fontStyle||'').includes('italic')?'italic':'normal';
    ctx.font=fi+' '+fw+' '+next.fontSize+'px '+(next.fontFamily||'Microsoft YaHei');
    const lines=(next.text||' ').split('\n');
    const width=Math.ceil(Math.max(...lines.map(line=>ctx.measureText(line).width))+next.fontSize/2);
    const height=Math.ceil(lines.length*next.fontSize*(next.lineHeight||1.2));
    return {annotations:{[id]:{...change,width,height}},isDesignState:true};
  });
  requestAnimationFrame(paintTextBounds);
}
function paintTextBounds(){
  const frame=document.getElementById('textBounds');
  const node=textSelection&&canvasStage?.findOne('#'+textSelection);
  frame.hidden=!node||!!textSession||activeTool!=='Text'||busy;
  if(frame.hidden)return;
  const bounds=canvasStage.container().getBoundingClientRect(),matrix=node.getAbsoluteTransform().getMatrix().slice();
  matrix[4]+=bounds.x;matrix[5]+=bounds.y;
  frame.dataset.surface=samplePointDark({x:matrix[4]-bounds.x+node.width()/2,y:matrix[5]-bounds.y+node.height()/2})?'dark':'light';
  frame.style.transform='matrix('+matrix.join(',')+')';
  frame.style.width=node.width()+'px';frame.style.height=node.height()+'px';
}
function repositionTextInput(){
  if(!textSession||!canvasStage)return;
  const layer=canvasStage.findOne('#FIE_design-layer');
  if(!layer)return;
  const bounds=canvasStage.container().getBoundingClientRect();
  const matrix=(textSession.node||layer).getAbsoluteTransform().getMatrix().slice();
  if(!textSession.node){
    const pt=layer.getAbsoluteTransform().point({x:textSession.x,y:textSession.y});
    matrix[4]=pt.x;matrix[5]=pt.y;
  }
  matrix[4]+=bounds.x;matrix[5]+=bounds.y;
  textSession.input.style.transform='matrix('+matrix.join(',')+')';
}
function scheduleTextBounds(){
  if(textBoundsFrame)return;
  textBoundsFrame=requestAnimationFrame(()=>{textBoundsFrame=null;paintTextBounds();repositionTextInput();});
}
function startTextResize(event){
  const handle=event.target.closest('[data-text-corner]');
  const node=textSelection&&canvasStage?.findOne('#'+textSelection);
  if(!handle||!node||busy||event.button!==0)return;
  event.preventDefault();event.stopPropagation();
  textRequest++;
  node.stopDrag();
  const corner=handle.dataset.textCorner;
  textResize={node,handle,pointerId:event.pointerId,
    original:{x:node.x(),y:node.y(),width:node.width(),height:node.height(),fontSize:node.fontSize()},
    inverse:node.getAbsoluteTransform().copy().invert(),position:node.getTransform().copy(),
    opposite:{x:corner.includes('w')?node.width():0,y:corner.includes('n')?node.height():0}};
  handle.setPointerCapture(event.pointerId);
}
function moveTextResize(event){
  if(!textResize||textResize.pointerId!==event.pointerId)return;
  const {node,original,inverse,position,opposite}=textResize;
  const bounds=canvasStage.container().getBoundingClientRect();
  const point=inverse.point({x:event.clientX-bounds.x,y:event.clientY-bounds.y});
  const diagonal={x:opposite.x?-original.width:original.width,y:opposite.y?-original.height:original.height};
  // 按对角线的投影等比例缩放，固定对角位置，让文本框和字号一起变化。
  const ratio=Math.max(8/original.fontSize,Math.min(500/original.fontSize,
    ((point.x-opposite.x)*diagonal.x+(point.y-opposite.y)*diagonal.y)/(original.width**2+original.height**2)));
  const origin=position.point({x:opposite.x*(1-ratio),y:opposite.y*(1-ratio)});
  node.setAttrs({...origin,width:original.width*ratio,height:original.height*ratio,fontSize:original.fontSize*ratio});
  node.getLayer().batchDraw();paintTextBounds();
}
function finishTextResize(cancel=false){
  if(!textResize)return;
  const {node,original,handle,pointerId}=textResize;textResize=null;
  if(handle.hasPointerCapture(pointerId))handle.releasePointerCapture(pointerId);
  if(cancel){node.setAttrs(original);node.getLayer().batchDraw();}
  else if(node.fontSize()!==original.fontSize){
    const change={x:node.x(),y:node.y(),width:node.width(),height:node.height(),fontSize:node.fontSize()};
    editor.updateState({annotations:{[node.id()]:change},isDesignState:true});
    textCommit=(async()=>{await nextFrame();await nextFrame();})();
  }
  paintTextBounds();
}
function resizeTextInput(){
  if(!textSession)return;
  const {input,style}=textSession;
  input.style.fontFamily='"'+style.fontFamily+'",sans-serif';
  input.style.fontSize=style.fontSize+'px';
  input.style.fontWeight=style.fontStyle.includes('bold')?'bold':'normal';
  input.style.fontStyle=style.fontStyle.includes('italic')?'italic':'normal';
  input.style.color=style.fill;input.style.lineHeight=String(style.lineHeight||1.2);
  const context=document.createElement('canvas').getContext('2d');
  context.font=input.style.fontStyle+' '+input.style.fontWeight+' '+style.fontSize+'px '+input.style.fontFamily;
  const lines=(input.value||input.placeholder).split('\n');
  textSession.width=Math.ceil(Math.max(...lines.map(line=>context.measureText(line).width))+style.fontSize/2);
  textSession.height=Math.ceil(lines.length*style.fontSize*(style.lineHeight||1.2));
  input.style.width=textSession.width+'px';input.style.height=textSession.height+'px';
}
async function finishText(cancel=false){
  textRequest++;
  finishTextResize(cancel);
  if(!textSession)return textCommit;
  const session=textSession;textSession=null;
  const value=session.input.value;session.input.remove();
  if(session.node){session.node.show();session.node.getLayer()?.batchDraw();}
  if(!cancel&&value.trim()){
    editor.updateState({annotations:{[session.id]:{...session.annotation,...session.style,
      id:session.id,name:'Text',text:value,x:session.x,y:session.y,width:session.width,height:session.height,
      stroke:'transparent',strokeWidth:0}},selectionsIds:[],isDesignState:true});
    textSelection=session.id;
    textCommit=(async()=>{await nextFrame();await nextFrame();})();
    await textCommit;
    const state=await readState();
    state.designLayer.findOne('#'+session.id)?.draggable(true);
  }
  paintTextBounds();
  send({action:'dirty',value:(currentKey||baseline)!==baseline});
}
async function beginText(event){
  const completion=finishText(),request=textRequest;
  await completion;
  if(request!==textRequest||activeTool!=='Text'||busy)return;
  const state=await readState(),layer=state.designLayer,stage=layer?.getStage();
  // 连续点击只接受最后一次请求，避免异步加载后出现重叠的输入框。
  if(request!==textRequest||activeTool!=='Text'||busy||!stage)return;
  const bounds=stage.container().getBoundingClientRect();
  const point={x:event.clientX-bounds.x,y:event.clientY-bounds.y};
  const hit=stage.getIntersection(point);
  if(hit&&hit.name()!=='Text'&&hit.attrs.draggable)return;
  const node=textNodeAtPoint(stage,point);
  const position=layer.getAbsoluteTransform().copy().invert().point(point);
  if(!node&&(position.x<0||position.y<0||position.x>state.shownImageDimensions.width||position.y>state.shownImageDimensions.height))return;
  const annotation=node?state.annotations[node.id()]:{};
  textSelection=node?node.id():null;
  if(node)Object.assign(textStyle,{fontFamily:annotation.fontFamily||'Microsoft YaHei',fontSize:annotation.fontSize||24,fontStyle:annotation.fontStyle||'normal',fill:annotation.fill||textStyle.fill});
  const darkBg=samplePointDark(point);
  const input=document.createElement('textarea');
  input.className='text-input';input.setAttribute('aria-label','输入文字');input.placeholder='输入文字';input.spellcheck=false;
  input.value=annotation.text||'';
  input.dataset.surface=resolveTextSurface(darkBg,(annotation.fill||textStyle.fill));
  const matrix=(node||layer).getAbsoluteTransform().getMatrix().slice();
  if(!node){matrix[4]=point.x;matrix[5]=point.y;}
  matrix[4]+=bounds.x;matrix[5]+=bounds.y;
  input.style.transform='matrix('+matrix.join(',')+')';
  textSession={id:node?node.id():'text-'+crypto.randomUUID(),annotation,node,input,darkBg,
    x:node?annotation.x:position.x,y:node?annotation.y:position.y,style:{...annotation,...textStyle}};
  if(node){node.hide();layer.batchDraw();}
  paintTextBounds();
  input.addEventListener('input',()=>{resizeTextInput();send({action:'dirty',value:input.value!==(annotation.text||'')||currentKey!==baseline});});
  input.addEventListener('keydown',event=>{
    if(event.isComposing||event.keyCode===229){event.stopPropagation();return;}
    if(event.key==='Escape'||(event.key==='Enter'&&!event.shiftKey)){
      event.preventDefault();event.stopPropagation();finishText(event.key==='Escape');
    }
  });
  // Filerobot's CanvasStage listens to container mouseenter and calls container.focus(),
  // which steals keyboard focus whenever the pointer drifts outside the text input box.
  // Keep focus pinned to the active text input until the user explicitly commits or cancels.
  input.addEventListener('blur',()=>{
    const active=textSession;
    if(!active||active.input!==input)return;
    queueMicrotask(()=>{
      if(textSession===active&&document.activeElement!==input&&(!document.activeElement||document.activeElement===document.body||document.activeElement.closest?.('#editor'))){
        input.focus({preventScroll:true});
      }
    });
  });
  document.body.appendChild(input);resizeTextInput();input.focus({preventScroll:true});
  input.setSelectionRange(input.value.length,input.value.length);
  syncDrawingStyle();
  await nextFrame();
  if(request===textRequest&&textSession?.input===input)input.focus({preventScroll:true});
}
function textNodeAtPoint(stage,point){
  const hit=stage.getIntersection(point);
  if(hit?.name()==='Text')return hit;
  if(hit?.attrs.draggable)return null;
  // 文字取消输入后，命中画布可能尚未重绘，按实际节点坐标查找。
  return [...stage.find('Text')].reverse().find(node=>{
    if(node.name()!=='Text'||!node.isVisible())return false;
    const local=node.getAbsoluteTransform().copy().invert().point(point);
    return local.x>=0&&local.y>=0&&local.x<=node.width()&&local.y<=node.height();
  })||null;
}
function buildToolConfig(tool){
  const base={stroke:drawingStyle.stroke,strokeWidth:drawingStyle.strokeWidth,opacity:drawingStyle.opacity,lineCap:'round',lineJoin:'round'};
  if(fillTools.has(tool))base.fill=drawingStyle.fillMode==='solid'?drawingStyle.stroke:'transparent';
  else if(tool==='Arrow'){base.fill=drawingStyle.stroke;const ptr=Math.max(10,Math.round(drawingStyle.strokeWidth*2.5+4));base.pointerLength=ptr;base.pointerWidth=ptr;}
  else base.fill='transparent';
  if(tool==='Pen'){base.tension=0.35;base.selectAnnotationAfterDrawing=false;}
  if(tool==='Rect')base.cornerRadius=drawingStyle.cornerRadius;
  return base;
}
async function updateDrawingStyle(change,commit=true){
  if(!ready||busy)return;
  Object.assign(drawingStyle,change);syncDrawingStyle();
  editor.render(Object.fromEntries([...drawingTools].map(tool=>[tool,buildToolConfig(tool)])));
  let selection=[];
  editor.updateState(state=>{
    selection=state.selectionsIds;
    const annotations={...state.annotations};
    let changed=false;
    for(const id of selection){
      const ann=annotations[id];
      if(!ann||!drawingTools.has(ann.name))continue;
      const patch={};
      if('stroke' in change){
        patch.stroke=change.stroke;
        if(ann.name==='Arrow')patch.fill=change.stroke;
        else if(fillTools.has(ann.name)&&ann.fill&&ann.fill!=='transparent')patch.fill=change.stroke;
      }
      if('strokeWidth' in change){
        patch.strokeWidth=change.strokeWidth;
        if(ann.name==='Arrow'){const ptr=Math.max(10,Math.round(change.strokeWidth*2.5+4));patch.pointerLength=ptr;patch.pointerWidth=ptr;}
      }
      if('fillMode' in change&&fillTools.has(ann.name))patch.fill=change.fillMode==='solid'?(ann.stroke||drawingStyle.stroke):'transparent';
      if('cornerRadius' in change&&ann.name==='Rect')patch.cornerRadius=change.cornerRadius;
      if('opacity' in change)patch.opacity=change.opacity;
      if(Object.keys(patch).length){annotations[id]={...ann,...patch};changed=true;}
    }
    return {toolId:'Image',selectionsIds:[],...(changed?{annotations,isDesignState:commit}:{})};
  });
  await nextFrame();
  editor.updateState(state=>{
    syncDrawingStyle({...state,selectionsIds:selection});
    return {toolId:activeTool,selectionsIds:selection};
  });
}
let sliderQueue=Promise.resolve();
function previewSliderStyle(change){
  if(!ready||busy)return;
  sliderQueue=sliderQueue.then(async()=>{
    if(!sliderPreAnnotations){
      const state=await readState();
      sliderPreAnnotations=state?.annotations?{...state.annotations}:null;
    }
    await updateDrawingStyle(change,false);
  });
}
function commitSliderStyle(change){
  if(!ready||busy)return;
  sliderQueue=sliderQueue.then(async()=>{
    if(sliderPreAnnotations){
      const pre=sliderPreAnnotations;
      sliderPreAnnotations=null;
      editor.updateState({annotations:pre,isDesignState:false});
      await nextFrame();
    }
    await updateDrawingStyle(change,true);
    await nextFrame();
    history=await readState();
  });
}
async function deleteAnnotationIds(idsToDelete,stateOverride=null){
  const state=stateOverride||await readState();
  const ids=[...idsToDelete].filter(id=>state.annotations?.[id]);
  if(ids.length===0)return 0;
  const nextAnnotations={...state.annotations};
  for(const id of ids)delete nextAnnotations[id];
  textSelection=null;activeSelectionIds=[];
  // Snapshot pre-delete design state for Undo, then replace annotations synchronously in one React batch
  // so React never renders an intermediate frame with annotations===null (which crashes Filerobot's AO hook).
  const snap={
    imgSrc:state.imgSrc,finetunes:state.finetunes,finetunesProps:state.finetunesProps,
    filter:state.filter,adjustments:state.adjustments,annotations:state.annotations,resize:state.resize
  };
  editor.updateState({annotations:null,selectionsIds:[],isDesignState:false});
  editor.updateState(st=>({
    annotations:nextAnnotations,
    selectionsIds:[],
    pastDesignStates:[snap,...(st.pastDesignStates||[])],
    futureDesignStates:[],
    hasUndo:true,
    hasRedo:false,
    isResetted:false,
    haveNotSavedChanges:true,
    isDesignState:false
  }));
  await nextFrame();
  history=await readState();
  currentKey=stateKey(history);
  send({action:'dirty',value:currentKey!==baseline});
  paintTextBounds();syncButtons();syncDrawingStyle(history);
  return ids.length;
}
async function deleteSelectedAnnotations(){
  if(!ready||busy||textSession)return;
  const state=await readState();
  const ids=new Set(state.selectionsIds||[]);
  if(textSelection&&state.annotations?.[textSelection])ids.add(textSelection);
  await deleteAnnotationIds(ids,state);
}
function segHitsRect(ax,ay,bx,by,x1,y1,x2,y2){
  let t0=0,t1=1;
  const dx=bx-ax,dy=by-ay;
  const clip=(p,q)=>{
    if(p===0)return q>=0;
    const r=q/p;
    if(p<0){if(r>t1)return false;if(r>t0)t0=r;}
    else{if(r<t0)return false;if(r<t1)t1=r;}
    return true;
  };
  return clip(-dx,ax-x1)&&clip(dx,x2-ax)&&clip(-dy,ay-y1)&&clip(dy,y2-ay);
}
function pointInPoly(px,py,pts){
  let inside=false;
  for(let i=0,j=pts.length-1;i<pts.length;j=i++){
    const xi=pts[i].x,yi=pts[i].y,xj=pts[j].x,yj=pts[j].y;
    if(((yi>py)!==(yj>py))&&(px<(xj-xi)*(py-yi)/(yj-yi)+xi))inside=!inside;
  }
  return inside;
}
function polyHitsRect(pts,x1,y1,x2,y2,filled,pad=0){
  const rx1=x1-pad,ry1=y1-pad,rx2=x2+pad,ry2=y2+pad;
  for(const p of pts)if(p.x>=rx1&&p.x<=rx2&&p.y>=ry1&&p.y<=ry2)return true;
  for(let i=0;i<pts.length;i++){
    const a=pts[i],b=pts[(i+1)%pts.length];
    if(segHitsRect(a.x,a.y,b.x,b.y,rx1,ry1,rx2,ry2))return true;
  }
  if(filled){
    if(pointInPoly((x1+x2)/2,(y1+y2)/2,pts))return true;
  }
  return false;
}
function sampleQuadratic(ax,ay,cx,cy,bx,by,out,steps=4){
  for(let k=1;k<=steps;k++){
    const t=k/steps,u=1-t;
    out.push({x:u*u*ax+2*u*t*cx+t*t*bx,y:u*u*ay+2*u*t*cy+t*t*by});
  }
}
function sampleCubic(ax,ay,c1x,c1y,c2x,c2y,bx,by,out,steps=4){
  for(let k=1;k<=steps;k++){
    const t=k/steps,u=1-t;
    out.push({
      x:u*u*u*ax+3*u*u*t*c1x+3*u*t*t*c2x+t*t*t*bx,
      y:u*u*u*ay+3*u*u*t*c1y+3*u*t*t*c2y+t*t*t*by
    });
  }
}
function roundedRectLocalPoints(w,h,r,steps=5){
  const pts=[];
  const addArc=(cx,cy,a0,a1)=>{
    for(let k=0;k<=steps;k++){
      const a=a0+(a1-a0)*(k/steps);
      pts.push({x:cx+Math.cos(a)*r,y:cy+Math.sin(a)*r});
    }
  };
  addArc(w-r,r,-Math.PI/2,0);
  addArc(w-r,h-r,0,Math.PI/2);
  addArc(r,h-r,Math.PI/2,Math.PI);
  addArc(r,r,Math.PI,Math.PI*1.5);
  return pts;
}
function arrowHeadLocalPoly(ax,ay,bx,by,length,width){
  const dx=bx-ax,dy=by-ay,dist=Math.hypot(dx,dy);
  if(dist<0.001)return null;
  const ux=dx/dist,uy=dy/dist,nx=-uy,ny=ux;
  const baseX=bx-ux*length,baseY=by-uy*length,hw=width/2;
  return [{x:bx,y:by},{x:baseX+nx*hw,y:baseY+ny*hw},{x:baseX-nx*hw,y:baseY-ny*hw}];
}
function annotationHitsRect(node,ann,x1,y1,x2,y2){
  const rect=node.getClientRect();
  if(rect.width<=0&&rect.height<=0)return false;
  const tf=node.getAbsoluteTransform();
  const absScale=Math.max(Math.abs(node.getAbsoluteScale().x||1),Math.abs(node.getAbsoluteScale().y||1));
  const pad=Math.max(3,((ann?.strokeWidth??4)*absScale)/2);
  if(rect.x-pad>x2||rect.x+rect.width+pad<x1||rect.y-pad>y2||rect.y+rect.height+pad<y1)return false;
  const curveSteps=Math.max(4,Math.min(16,Math.ceil(4*absScale)));
  const name=ann?.name||node.name?.();
  if(name==='Pen'||name==='Line'||name==='Arrow'){
    const raw=node.points?.()||ann?.points;
    if(Array.isArray(raw)&&raw.length>=4){
      const localPts=[{x:raw[0],y:raw[1]}];
      const tension=typeof node.tension==='function'?node.tension():(ann?.tension||0);
      if(tension!==0&&raw.length>4&&typeof node.getTensionPoints==='function'){
        const tp=node.getTensionPoints();
        if(Array.isArray(tp)&&tp.length>=4){
          sampleQuadratic(raw[0],raw[1],tp[0],tp[1],tp[2],tp[3],localPts,curveSteps);
          let px=tp[2],py=tp[3];
          for(let r=4;r<tp.length-2;r+=6){
            sampleCubic(px,py,tp[r],tp[r+1],tp[r+2],tp[r+3],tp[r+4],tp[r+5],localPts,curveSteps);
            px=tp[r+4];py=tp[r+5];
          }
          sampleQuadratic(px,py,tp[tp.length-2],tp[tp.length-1],raw[raw.length-2],raw[raw.length-1],localPts,curveSteps);
        }
      }
      if(localPts.length===1){
        for(let i=2;i<raw.length;i+=2)localPts.push({x:raw[i],y:raw[i+1]});
      }
      let prev=tf.point(localPts[0]);
      for(let i=1;i<localPts.length;i++){
        const cur=tf.point(localPts[i]);
        if(segHitsRect(prev.x,prev.y,cur.x,cur.y,x1-pad,y1-pad,x2+pad,y2+pad))return true;
        prev=cur;
      }
      if(name==='Arrow'){
        const pLen=typeof node.pointerLength==='function'?node.pointerLength():(ann?.pointerLength||12);
        const pWid=typeof node.pointerWidth==='function'?node.pointerWidth():(ann?.pointerWidth||12);
        const endAt=typeof node.pointerAtEnding==='function'?node.pointerAtEnding():true;
        const startAt=typeof node.pointerAtBeginning==='function'?node.pointerAtBeginning():false;
        if(endAt){
          const head=arrowHeadLocalPoly(raw[raw.length-4],raw[raw.length-3],raw[raw.length-2],raw[raw.length-1],pLen,pWid);
          if(head&&polyHitsRect(head.map(p=>tf.point(p)),x1,y1,x2,y2,true,Math.max(1,pad*0.35)))return true;
        }
        if(startAt){
          const head=arrowHeadLocalPoly(raw[2],raw[3],raw[0],raw[1],pLen,pWid);
          if(head&&polyHitsRect(head.map(p=>tf.point(p)),x1,y1,x2,y2,true,Math.max(1,pad*0.35)))return true;
        }
      }
      return false;
    }
  }
  if(name==='Rect'||name==='Text'||name==='Image'){
    if(name==='Image'&&Array.isArray(ann?._mosaicPoints)&&ann._mosaicPoints.length>=2){
      const mPad=Math.max(3,((ann._mosaicBrush||24)*absScale)/2);
      const pts=ann._mosaicPoints;
      if(pts.length===2){
        const p=tf.point({x:pts[0],y:pts[1]});
        return p.x>=x1-mPad&&p.x<=x2+mPad&&p.y>=y1-mPad&&p.y<=y2+mPad;
      }
      let prev=tf.point({x:pts[0],y:pts[1]});
      for(let i=2;i<pts.length;i+=2){
        const cur=tf.point({x:pts[i],y:pts[i+1]});
        if(segHitsRect(prev.x,prev.y,cur.x,cur.y,x1-mPad,y1-mPad,x2+mPad,y2+mPad))return true;
        prev=cur;
      }
      return false;
    }
    const w=node.width?.()||0,h=node.height?.()||0;
    if(w>0&&h>0){
      const rawR=name==='Rect'?(typeof node.cornerRadius==='function'?node.cornerRadius():(ann?.cornerRadius||0)):0;
      const r=Math.max(0,Math.min(Array.isArray(rawR)?rawR[0]||0:Number(rawR)||0,w/2,h/2));
      const arcSteps=Math.max(5,Math.min(16,Math.ceil(5*absScale)));
      const local=r>0.5?roundedRectLocalPoints(w,h,r,arcSteps):[{x:0,y:0},{x:w,y:0},{x:w,y:h},{x:0,y:h}];
      const pts=local.map(p=>tf.point(p));
      const filled=name==='Text'||name==='Image'||Boolean(ann?.fill&&ann.fill!=='transparent');
      return polyHitsRect(pts,x1,y1,x2,y2,filled,name==='Rect'?pad:0);
    }
  }
  if(name==='Ellipse'){
    const rx=node.radiusX?.()||0,ry=node.radiusY?.()||0;
    if(rx>0&&ry>0){
      const segs=Math.max(24,Math.min(64,Math.ceil(24*absScale)));
      const pts=[];
      for(let i=0;i<segs;i++){const a=(i/segs)*Math.PI*2;pts.push(tf.point({x:Math.cos(a)*rx,y:Math.sin(a)*ry}));}
      const filled=Boolean(ann?.fill&&ann.fill!=='transparent');
      return polyHitsRect(pts,x1,y1,x2,y2,filled,pad);
    }
  }
  if(name==='Polygon'){
    const r=node.radius?.()||0,sides=node.sides?.()||3;
    if(r>0){
      const pts=[];
      for(let i=0;i<sides;i++){const a=(i/sides)*Math.PI*2;pts.push(tf.point({x:r*Math.sin(a),y:-r*Math.cos(a)}));}
      const filled=Boolean(ann?.fill&&ann.fill!=='transparent');
      return polyHitsRect(pts,x1,y1,x2,y2,filled,pad);
    }
  }
  return true;
}
function annotationsInMarquee(state,left,top,right,bottom){
  if(!canvasStage||!state?.annotations)return [];
  const bounds=canvasStage.container().getBoundingClientRect();
  const x1=left-bounds.x,y1=top-bounds.y,x2=right-bounds.x,y2=bottom-bounds.y;
  const hits=[];
  for(const id of Object.keys(state.annotations)){
    const node=canvasStage.findOne('#'+id);
    if(!node||!node.isVisible())continue;
    if(annotationHitsRect(node,state.annotations[id],x1,y1,x2,y2))hits.push(id);
  }
  return hits;
}
function clearErasePreview(){
  if(erasePreviewFrame){cancelAnimationFrame(erasePreviewFrame);erasePreviewFrame=null;}
  if(!erasePreviewMap.size)return;
  for(const entry of erasePreviewMap.values()){
    try{entry.node.opacity(entry.opacity);}catch{}
  }
  erasePreviewMap.clear();
  canvasStage?.findOne('#FIE_design-layer')?.batchDraw();
}
function updateErasePreview(){
  erasePreviewFrame=null;
  if(!eraseDrag||!canvasStage)return;
  const moved=Math.hypot(eraseDrag.curX-eraseDrag.startX,eraseDrag.curY-eraseDrag.startY)>=5;
  if(!moved){clearErasePreview();return;}
  const state=eraseDrag.state;
  const hits=new Set(annotationsInMarquee(state,Math.min(eraseDrag.startX,eraseDrag.curX),Math.min(eraseDrag.startY,eraseDrag.curY),Math.max(eraseDrag.startX,eraseDrag.curX),Math.max(eraseDrag.startY,eraseDrag.curY)));
  let dirtyLayer=false;
  for(const [id,entry] of [...erasePreviewMap.entries()]){
    if(!hits.has(id)){try{entry.node.opacity(entry.opacity);}catch{}erasePreviewMap.delete(id);dirtyLayer=true;}
  }
  for(const id of hits){
    if(erasePreviewMap.has(id))continue;
    const node=canvasStage.findOne('#'+id);
    if(!node)continue;
    const orig=node.opacity();
    erasePreviewMap.set(id,{node,opacity:orig});
    node.opacity(orig*0.35);
    dirtyLayer=true;
  }
  if(dirtyLayer)canvasStage.findOne('#FIE_design-layer')?.batchDraw();
  showStatus(hits.size?'松开清除 '+hits.size+' 个标注':'框选要清除的标注');
}
function cancelEraseMarquee(){
  if(!eraseDrag)return;
  eraseDrag=null;
  clearErasePreview();
  document.getElementById('eraseMarquee').hidden=true;
  showStatus('');
}
function startEraseMarquee(event){
  if(!canvasStage||!ready||busy)return;
  eraseDrag={startX:event.clientX,startY:event.clientY,curX:event.clientX,curY:event.clientY,state:history};
  readState().then(st=>{if(eraseDrag)eraseDrag.state=st;});
  const box=document.getElementById('eraseMarquee');
  box.style.left=event.clientX+'px';box.style.top=event.clientY+'px';
  box.style.width='0px';box.style.height='0px';box.hidden=false;
}
function moveEraseMarquee(event){
  if(!eraseDrag)return;
  eraseDrag.curX=event.clientX;eraseDrag.curY=event.clientY;
  const left=Math.min(eraseDrag.startX,eraseDrag.curX),top=Math.min(eraseDrag.startY,eraseDrag.curY);
  const w=Math.abs(eraseDrag.curX-eraseDrag.startX),h=Math.abs(eraseDrag.curY-eraseDrag.startY);
  const box=document.getElementById('eraseMarquee');
  box.style.left=left+'px';box.style.top=top+'px';box.style.width=w+'px';box.style.height=h+'px';
  if(!erasePreviewFrame)erasePreviewFrame=requestAnimationFrame(updateErasePreview);
}
async function finishEraseMarquee(){
  if(!eraseDrag)return;
  const {startX,startY,curX,curY}=eraseDrag;
  eraseDrag=null;
  clearErasePreview();
  document.getElementById('eraseMarquee').hidden=true;
  const state=await readState();
  const moved=Math.hypot(curX-startX,curY-startY)>=5;
  let targets=[];
  if(moved){
    targets=annotationsInMarquee(state,Math.min(startX,curX),Math.min(startY,curY),Math.max(startX,curX),Math.max(startY,curY));
  }else if(canvasStage){
    const bounds=canvasStage.container().getBoundingClientRect();
    const point={x:startX-bounds.x,y:startY-bounds.y};
    const hit=canvasStage.getIntersection(point);
    const hitId=hit?.id?.();
    if(hitId&&state.annotations?.[hitId])targets=[hitId];
    else{
      const tNode=textNodeAtPoint(canvasStage,point);
      if(tNode&&state.annotations?.[tNode.id()])targets=[tNode.id()];
    }
  }
  if(targets.length){
    const n=await deleteAnnotationIds(targets,state);
    if(n>0)flashStatus('已清除 '+n+' 个标注（Ctrl+Z 可撤销）');
  }else if(moved){
    flashStatus('框选区域内没有标注');
  }else{
    showStatus('');
  }
}
async function copySelectedAnnotations(){
  if(!ready||busy||textSession)return false;
  const state=await readState();
  const ids=new Set(state.selectionsIds||[]);
  if(textSelection&&state.annotations?.[textSelection])ids.add(textSelection);
  if(ids.size===0)return false;
  copiedAnnotations=[...ids].map(id=>state.annotations[id]).filter(Boolean).map(ann=>({...ann,points:Array.isArray(ann.points)?ann.points.slice():ann.points}));
  pasteStep=0;
  if(copiedAnnotations.length)flashStatus('已复制标注，按 Ctrl+V 粘贴');
  return copiedAnnotations.length>0;
}
async function pasteCopiedAnnotations(){
  if(!ready||busy||textSession||!copiedAnnotations.length)return false;
  const state=await readState();
  pasteStep++;
  const offset=16*pasteStep;
  const nextAnnotations={...state.annotations};
  const created=[];
  for(const ann of copiedAnnotations){
    const newId=(ann.name||'item').toLowerCase()+'-'+crypto.randomUUID();
    const copy={...ann,id:newId,x:(ann.x||0)+offset,y:(ann.y||0)+offset};
    if(Array.isArray(ann.points))copy.points=ann.points.slice();
    nextAnnotations[newId]=copy;
    created.push(newId);
  }
  if(!created.length)return false;
  const onlyText=created.length===1&&nextAnnotations[created[0]]?.name==='Text';
  if(onlyText){activeTool='Text';textSelection=created[0];activeSelectionIds=[];}
  else{textSelection=null;activeSelectionIds=created;}
  editor.updateState({annotations:nextAnnotations,selectionsIds:activeSelectionIds,isDesignState:true});
  await nextFrame();await nextFrame();
  if(onlyText&&textSelection)canvasStage?.findOne('#'+textSelection)?.draggable(true);
  paintTextBounds();syncButtons();
  return true;
}
async function duplicateSelectedAnnotations(){
  if(!ready||busy||textSession)return;
  const state=await readState();
  const ids=new Set(state.selectionsIds||[]);
  if(textSelection&&state.annotations?.[textSelection])ids.add(textSelection);
  if(ids.size===0)return;
  const nextAnnotations={...state.annotations};
  const created=[];
  for(const id of ids){
    const ann=state.annotations[id];
    if(!ann)continue;
    const newId=(ann.name||'item').toLowerCase()+'-'+crypto.randomUUID();
    const copy={...ann,id:newId,x:(ann.x||0)+16,y:(ann.y||0)+16};
    if(Array.isArray(ann.points))copy.points=ann.points.slice();
    nextAnnotations[newId]=copy;
    created.push(newId);
  }
  if(!created.length)return;
  if(activeTool==='Text'&&created.length===1)textSelection=created[0];
  activeSelectionIds=activeTool==='Text'?[]:created;
  editor.updateState({annotations:nextAnnotations,selectionsIds:activeSelectionIds,isDesignState:true});
  await nextFrame();await nextFrame();
  if(activeTool==='Text'&&textSelection)canvasStage?.findOne('#'+textSelection)?.draggable(true);
  paintTextBounds();syncButtons();
}
async function nudgeSelectedAnnotations(dx,dy){
  if(!ready||busy||textSession)return;
  const state=await readState();
  const ids=new Set(state.selectionsIds||[]);
  if(textSelection&&state.annotations?.[textSelection])ids.add(textSelection);
  if(ids.size===0)return;
  const nextAnnotations={...state.annotations};
  for(const id of ids){
    const ann=nextAnnotations[id];
    if(!ann)continue;
    nextAnnotations[id]={...ann,x:(ann.x||0)+dx,y:(ann.y||0)+dy};
  }
  editor.updateState({annotations:nextAnnotations,isDesignState:true});
  await nextFrame();paintTextBounds();
}
function hideMosaicCursor(){
  const el=document.getElementById('mosaicBrushCursor');
  if(el)el.hidden=true;
}
function updateMosaicCursor(event){
  const el=document.getElementById('mosaicBrushCursor');
  if(!el)return;
  if(activeTool!=='Mosaic'||mosaicStyle.mode!=='brush'||!canvasStage||!ready||busy){
    el.hidden=true;return;
  }
  const overCanvas=Boolean(mosaicDrag||event.target?.closest?.('.konvajs-content'));
  if(!overCanvas){el.hidden=true;return;}
  const ib=window.imageBounds();
  const inside=Boolean(mosaicDrag||!ib||(event.clientX>=ib[0]&&event.clientX<=ib[0]+ib[2]&&event.clientY>=ib[1]&&event.clientY<=ib[1]+ib[3]));
  if(!inside){
    el.hidden=true;
    if(canvasStage.content)canvasStage.content.style.cursor='default';
    return;
  }
  const layer=canvasStage.findOne('#FIE_design-layer');
  const scale=Math.abs(layer?.getAbsoluteScale?.().x||canvasStage.scaleX()||1);
  const dia=Math.max(8,Math.round((mosaicPresets[mosaicStyle.size]?.brush||22)*scale));
  el.style.width=dia+'px';el.style.height=dia+'px';
  el.style.left=event.clientX+'px';el.style.top=event.clientY+'px';
  el.hidden=false;
  if(canvasStage.content)canvasStage.content.style.cursor='none';
}
function getMosaicSource(state){
  const sw=state?.shownImageDimensions?.width,sh=state?.shownImageDimensions?.height,orig=state?.originalImage;
  if(!(sw>0&&sh>0&&orig))return null;
  const flipX=Boolean(state.adjustments?.isFlippedX),flipY=Boolean(state.adjustments?.isFlippedY);
  const preset=mosaicPresets[mosaicStyle.size]||mosaicPresets[2];
  const effect=mosaicStyle.effect;
  const filterKey=typeof state.filter==='function'?(state.filter.name||state.filter.toString()):String(state.filter||'');
  const finetunesKey=Array.isArray(state.finetunes)?state.finetunes.map(f=>typeof f==='function'?(f.name||f.toString()):String(f)).join(','):'';
  const key=[effect,mosaicStyle.size,Math.round(sw),Math.round(sh),flipX?1:0,flipY?1:0,filterKey,finetunesKey,JSON.stringify(state.finetunesProps||{})].join('|');
  if(mosaicSourceCache&&mosaicSourceCache.key===key)return mosaicSourceCache;
  const natScale=Math.max((orig.width||sw)/sw,(orig.height||sh)/sh,1);
  const maxDimScale=(effect==='pixelate'?2600:2400)/Math.max(sw,sh);
  const resScale=effect==='pixelate'?Math.max(1,Math.min(2.5,Math.max(2,natScale),maxDimScale)):Math.max(1,Math.min(2,natScale,maxDimScale));
  const cw=Math.max(2,Math.round(sw*resScale)),ch=Math.max(2,Math.round(sh*resScale));
  const baseNode=canvasStage?.findOne('#FIE_original-image');
  const cachedBase=baseNode?.isCached?.()&&(baseNode._getCachedSceneCanvas?.()?._canvas||baseNode._cache?.get?.('canvas')?.filter?._canvas||baseNode._cache?.get?.('canvas')?.scene?._canvas);
  const baseImg=cachedBase||orig;
  const srcCanvas=document.createElement('canvas');
  srcCanvas.width=cw;srcCanvas.height=ch;
  const sctx=srcCanvas.getContext('2d');
  if(effect==='blur'){
    const blurPx=Math.max(2,Math.round(preset.blur*resScale));
    const pad=blurPx*2;
    const tmp=document.createElement('canvas');
    tmp.width=cw+pad*2;tmp.height=ch+pad*2;
    const tctx=tmp.getContext('2d');
    tctx.save();
    if(flipX||flipY){tctx.translate(flipX?tmp.width:0,flipY?tmp.height:0);tctx.scale(flipX?-1:1,flipY?-1:1);}
    tctx.drawImage(baseImg,pad,pad,cw,ch);
    tctx.restore();
    // Extend only the 1px outer edges into pad so blur never pulls transparent borders inward or pollutes interior PNG alpha.
    tctx.drawImage(tmp,pad,pad,cw,1,pad,0,cw,pad);
    tctx.drawImage(tmp,pad,pad+ch-1,cw,1,pad,pad+ch,cw,pad);
    tctx.drawImage(tmp,pad,0,1,tmp.height,0,0,pad,tmp.height);
    tctx.drawImage(tmp,pad+cw-1,0,1,tmp.height,pad+cw,0,pad,tmp.height);
    sctx.filter='blur('+blurPx+'px)';
    sctx.drawImage(tmp,-pad,-pad);
    sctx.filter='none';
    mosaicSourceCache={key,effect,canvas:srcCanvas,sw,sh,cw,ch,resScale};
    return mosaicSourceCache;
  }
  const tileCss=Math.max(3,Math.min(preset.block,Math.floor(Math.min(sw,sh)/6)||3));
  const cols=Math.max(2,Math.round(sw/tileCss));
  const rows=Math.max(2,Math.round(sh/tileCss));
  const sampleScale=Math.min(1,1200/Math.max(cw,ch));
  const ww=Math.max(cols*4,Math.round(cw*sampleScale));
  const wh=Math.max(rows*4,Math.round(ch*sampleScale));
  const work=document.createElement('canvas');
  work.width=ww;work.height=wh;
  const wctx=work.getContext('2d',{willReadFrequently:true});
  wctx.imageSmoothingEnabled=true;
  wctx.save();
  if(flipX||flipY){wctx.translate(flipX?ww:0,flipY?wh:0);wctx.scale(flipX?-1:1,flipY?-1:1);}
  wctx.drawImage(baseImg,0,0,ww,wh);
  wctx.restore();
  const data=wctx.getImageData(0,0,ww,wh).data;
  const tileColors=new Array(cols*rows);
  const sr=new Float32Array(16),sg=new Float32Array(16),sb=new Float32Array(16),sa=new Float32Array(16),sl=new Float32Array(16);
  for(let r=0;r<rows;r++){
    const wy0=(r*wh)/rows,wy1=((r+1)*wh)/rows;
    const ty0=Math.round((r*ch)/rows),ty1=Math.round(((r+1)*ch)/rows);
    for(let c=0;c<cols;c++){
      const wx0=(c*ww)/cols,wx1=((c+1)*ww)/cols;
      let sumL=0,sumA=0,alphaWeight=0,k=0;
      for(let sy=0;sy<4;sy++){
        const py=Math.min(wh-1,Math.floor(wy0+((sy+0.5)/4)*(wy1-wy0)));
        const rowOff=py*ww*4;
        for(let sx=0;sx<4;sx++){
          const px=Math.min(ww-1,Math.floor(wx0+((sx+0.5)/4)*(wx1-wx0)));
          const off=rowOff+px*4;
          const R=data[off],G=data[off+1],B=data[off+2],A=data[off+3];
          const L=0.299*R+0.587*G+0.114*B;
          sr[k]=R;sg[k]=G;sb[k]=B;sa[k]=A;sl[k]=L;
          sumA+=A;
          if(A>0){sumL+=L*A;alphaWeight+=A;}
          k++;
        }
      }
      const avgA=sumA/16;
      if(avgA<4||alphaWeight<=0){
        tileColors[r*cols+c]=null;
        continue;
      }
      const meanL=sumL/alphaWeight;
      let wr=0,wg=0,wb=0,wt=0;
      for(let i=0;i<16;i++){
        if(sa[i]===0)continue;
        const w=(sa[i]/255)*(1+4.5*Math.abs(sl[i]-meanL)/255);
        wr+=sr[i]*w;wg+=sg[i]*w;wb+=sb[i]*w;wt+=w;
      }
      const R=Math.round(wr/wt),G=Math.round(wg/wt),B=Math.round(wb/wt);
      const color=avgA>=252?('rgb('+R+','+G+','+B+')'):('rgba('+R+','+G+','+B+','+(avgA/255).toFixed(3)+')');
      tileColors[r*cols+c]=color;
      const tx0=Math.round((c*cw)/cols),tx1=Math.round(((c+1)*cw)/cols);
      sctx.fillStyle=color;
      sctx.fillRect(tx0,ty0,tx1-tx0,ty1-ty0);
    }
  }
  mosaicSourceCache={key,effect,canvas:srcCanvas,sw,sh,cw,ch,resScale,cols,rows,tileColors};
  return mosaicSourceCache;
}
function clientToImageLocal(event,layer,sw,sh){
  const bounds=canvasStage.container().getBoundingClientRect();
  const stagePt={x:event.clientX-bounds.x,y:event.clientY-bounds.y};
  const pt=layer.getAbsoluteTransform().copy().invert().point(stagePt);
  return {x:Math.max(0,Math.min(sw,pt.x)),y:Math.max(0,Math.min(sh,pt.y))};
}
function paintMosaicBrushSegment(drag,fromPt,toPt){
  const {previewCtx,source,brushDia,resScale,cw,ch}=drag;
  if(source.effect==='pixelate'){
    const {cols,rows,tileColors,sw,sh}=source;
    const tw=sw/cols,th=sh/rows;
    const r=Math.max(brushDia/2,Math.max(tw,th)*0.55);
    const rSq=r*r;
    const dx=toPt.x-fromPt.x,dy=toPt.y-fromPt.y,lenSq=dx*dx+dy*dy;
    const cMin=Math.max(0,Math.floor((Math.min(fromPt.x,toPt.x)-r)/tw));
    const cMax=Math.min(cols-1,Math.floor((Math.max(fromPt.x,toPt.x)+r)/tw));
    const rMin=Math.max(0,Math.floor((Math.min(fromPt.y,toPt.y)-r)/th));
    const rMax=Math.min(rows-1,Math.floor((Math.max(fromPt.y,toPt.y)+r)/th));
    const tapC=Math.max(0,Math.min(cols-1,Math.floor(fromPt.x/tw)));
    const tapR=Math.max(0,Math.min(rows-1,Math.floor(fromPt.y/th)));
    let changed=false;
    for(let row=rMin;row<=rMax;row++){
      const cy=(row+0.5)*th;
      for(let c=cMin;c<=cMax;c++){
        const idx=row*cols+c;
        if(drag.paintedTiles[idx])continue;
        let hit=lenSq<1e-3&&c===tapC&&row===tapR;
        if(!hit){
          const cx=(c+0.5)*tw;
          const t=lenSq>0?Math.max(0,Math.min(1,((cx-fromPt.x)*dx+(cy-fromPt.y)*dy)/lenSq)):0;
          const px=fromPt.x+t*dx,py=fromPt.y+t*dy;
          hit=(cx-px)*(cx-px)+(cy-py)*(cy-py)<=rSq;
        }
        if(!hit)continue;
        drag.paintedTiles[idx]=1;
        const color=tileColors[idx];
        if(!color)continue;
        const tx0=Math.round((c*cw)/cols),tx1=Math.round(((c+1)*cw)/cols);
        const ty0=Math.round((row*ch)/rows),ty1=Math.round(((row+1)*ch)/rows);
        previewCtx.fillStyle=color;
        previewCtx.fillRect(tx0,ty0,tx1-tx0,ty1-ty0);
        if(c<drag.tileMinC)drag.tileMinC=c;
        if(c>drag.tileMaxC)drag.tileMaxC=c;
        if(row<drag.tileMinR)drag.tileMinR=row;
        if(row>drag.tileMaxR)drag.tileMaxR=row;
        changed=true;
      }
    }
    if(changed)drag.layer.batchDraw();
    return;
  }
  const {maskCtx}=drag;
  const r=(brushDia/2)*resScale;
  const ax=fromPt.x*resScale,ay=fromPt.y*resScale,bx=toPt.x*resScale,by=toPt.y*resScale;
  maskCtx.lineCap='round';maskCtx.lineJoin='round';maskCtx.lineWidth=brushDia*resScale;
  maskCtx.strokeStyle='#000';
  maskCtx.beginPath();maskCtx.moveTo(ax,ay);maskCtx.lineTo(bx,by);maskCtx.stroke();
  const dx=Math.max(0,Math.floor(Math.min(ax,bx)-r-2));
  const dy=Math.max(0,Math.floor(Math.min(ay,by)-r-2));
  const dx2=Math.min(cw,Math.ceil(Math.max(ax,bx)+r+2));
  const dy2=Math.min(ch,Math.ceil(Math.max(ay,by)+r+2));
  const dw=dx2-dx,dh=dy2-dy;
  if(dw<=0||dh<=0)return;
  previewCtx.save();
  previewCtx.beginPath();previewCtx.rect(dx,dy,dw,dh);previewCtx.clip();
  previewCtx.clearRect(dx,dy,dw,dh);
  previewCtx.drawImage(drag.maskCanvas,dx,dy,dw,dh,dx,dy,dw,dh);
  previewCtx.globalCompositeOperation='source-in';
  previewCtx.drawImage(source.canvas,dx,dy,dw,dh,dx,dy,dw,dh);
  previewCtx.restore();
  drag.layer.batchDraw();
}
function paintMosaicBoxPreview(drag,endPt){
  const {startPt,previewCtx,source,resScale,cw,ch}=drag;
  previewCtx.clearRect(0,0,cw,ch);
  const x1=Math.min(startPt.x,endPt.x),y1=Math.min(startPt.y,endPt.y);
  const x2=Math.max(startPt.x,endPt.x),y2=Math.max(startPt.y,endPt.y);
  const sx=Math.floor(x1*resScale),sy=Math.floor(y1*resScale);
  const sw=Math.ceil((x2-x1)*resScale),sh=Math.ceil((y2-y1)*resScale);
  if(sw>1&&sh>1){
    previewCtx.imageSmoothingEnabled=source.effect==='blur';
    previewCtx.drawImage(source.canvas,sx,sy,sw,sh,sx,sy,sw,sh);
    previewCtx.save();
    previewCtx.strokeStyle='#3b6eb5';
    previewCtx.lineWidth=Math.max(1.5,1.5*resScale);
    previewCtx.setLineDash([5*resScale,4*resScale]);
    previewCtx.strokeRect(sx+0.5,sy+0.5,Math.max(1,sw-1),Math.max(1,sh-1));
    previewCtx.restore();
  }
  drag.layer.batchDraw();
}
function cancelMosaicDrag(){
  mosaicStartSeq++;
  mosaicPointerDown=false;
  if(!mosaicDrag)return;
  const drag=mosaicDrag;
  mosaicDrag=null;
  try{drag.previewNode.destroy();drag.layer.batchDraw();}catch{}
}
async function startMosaicDrag(event){
  if(!canvasStage||!ready||busy)return;
  if(mosaicDrag)cancelMosaicDrag();
  const seq=++mosaicStartSeq;
  mosaicPointerDown=true;
  const state=await readState();
  if(seq!==mosaicStartSeq||activeTool!=='Mosaic'||busy){if(seq===mosaicStartSeq)mosaicPointerDown=false;return;}
  const layer=canvasStage.findOne('#FIE_design-layer');
  const origNode=canvasStage.findOne('#FIE_original-image');
  if(!layer||!origNode){mosaicPointerDown=false;return;}
  const source=getMosaicSource(state);
  if(!source){mosaicPointerDown=false;return;}
  const ib=window.imageBounds();
  if(ib&&(event.clientX<ib[0]||event.clientX>ib[0]+ib[2]||event.clientY<ib[1]||event.clientY>ib[1]+ib[3])){mosaicPointerDown=false;return;}
  const startPt=clientToImageLocal(event,layer,source.sw,source.sh);
  if(mosaicDrag){try{mosaicDrag.previewNode.destroy();}catch{}mosaicDrag=null;}
  const previewCanvas=document.createElement('canvas');
  previewCanvas.width=source.cw;previewCanvas.height=source.ch;
  const previewCtx=previewCanvas.getContext('2d');
  const KonvaImage=origNode.constructor;
  const previewNode=new KonvaImage({image:previewCanvas,x:0,y:0,width:source.sw,height:source.sh,listening:false});
  layer.add(previewNode);
  const preset=mosaicPresets[mosaicStyle.size]||mosaicPresets[2];
  const isBrush=mosaicStyle.mode==='brush';
  let maskCanvas=null,maskCtx=null,paintedTiles=null;
  if(isBrush){
    if(source.effect==='pixelate'){
      paintedTiles=new Uint8Array(source.cols*source.rows);
    }else{
      maskCanvas=document.createElement('canvas');
      maskCanvas.width=source.cw;maskCanvas.height=source.ch;
      maskCtx=maskCanvas.getContext('2d');
    }
  }
  mosaicDrag={
    mode:mosaicStyle.mode,layer,source,resScale:source.resScale,cw:source.cw,ch:source.ch,
    brushDia:preset.brush,startPt,lastPt:startPt,points:[startPt.x,startPt.y],
    minX:startPt.x,minY:startPt.y,maxX:startPt.x,maxY:startPt.y,
    tileMinC:Infinity,tileMaxC:-1,tileMinR:Infinity,tileMaxR:-1,paintedTiles,
    previewCanvas,previewCtx,maskCanvas,maskCtx,previewNode
  };
  if(isBrush){
    paintMosaicBrushSegment(mosaicDrag,startPt,{x:startPt.x+0.01,y:startPt.y+0.01});
  }
  if(!mosaicPointerDown){
    if(isBrush)finishMosaicDrag();
    else cancelMosaicDrag();
  }
}
function moveMosaicDrag(event){
  if(!mosaicDrag)return;
  const pt=clientToImageLocal(event,mosaicDrag.layer,mosaicDrag.source.sw,mosaicDrag.source.sh);
  if(mosaicDrag.mode==='brush'){
    if(Math.hypot(pt.x-mosaicDrag.lastPt.x,pt.y-mosaicDrag.lastPt.y)<1.5)return;
    paintMosaicBrushSegment(mosaicDrag,mosaicDrag.lastPt,pt);
    mosaicDrag.lastPt=pt;
    mosaicDrag.points.push(pt.x,pt.y);
    mosaicDrag.minX=Math.min(mosaicDrag.minX,pt.x);mosaicDrag.minY=Math.min(mosaicDrag.minY,pt.y);
    mosaicDrag.maxX=Math.max(mosaicDrag.maxX,pt.x);mosaicDrag.maxY=Math.max(mosaicDrag.maxY,pt.y);
  }else{
    mosaicDrag.lastPt=pt;
    paintMosaicBoxPreview(mosaicDrag,pt);
  }
}
function finishMosaicDrag(){
  if(!mosaicDrag)return;
  const drag=mosaicDrag;
  mosaicDrag=null;
  const {mode,source,resScale,brushDia,layer,previewNode}=drag;
  let x1,y1,boxW,boxH,sx,sy,scw,sch;
  if(mode==='brush'&&source.effect==='pixelate'){
    if(drag.tileMinC>drag.tileMaxC){
      try{previewNode.destroy();layer.batchDraw();}catch{}
      return;
    }
    sx=Math.round((drag.tileMinC*source.cw)/source.cols);
    sy=Math.round((drag.tileMinR*source.ch)/source.rows);
    const sx2=Math.round(((drag.tileMaxC+1)*source.cw)/source.cols);
    const sy2=Math.round(((drag.tileMaxR+1)*source.ch)/source.rows);
    scw=Math.max(1,sx2-sx);sch=Math.max(1,sy2-sy);
    x1=sx/resScale;y1=sy/resScale;boxW=scw/resScale;boxH=sch/resScale;
  }else{
    let x2,y2;
    if(mode==='brush'){
      const pad=brushDia/2+2;
      x1=Math.max(0,Math.floor(drag.minX-pad));
      y1=Math.max(0,Math.floor(drag.minY-pad));
      x2=Math.min(source.sw,Math.ceil(drag.maxX+pad));
      y2=Math.min(source.sh,Math.ceil(drag.maxY+pad));
    }else{
      x1=Math.max(0,Math.floor(Math.min(drag.startPt.x,drag.lastPt.x)));
      y1=Math.max(0,Math.floor(Math.min(drag.startPt.y,drag.lastPt.y)));
      x2=Math.min(source.sw,Math.ceil(Math.max(drag.startPt.x,drag.lastPt.x)));
      y2=Math.min(source.sh,Math.ceil(Math.max(drag.startPt.y,drag.lastPt.y)));
    }
    boxW=x2-x1;boxH=y2-y1;
    if(boxW<2||boxH<2){
      try{previewNode.destroy();layer.batchDraw();}catch{}
      return;
    }
    sx=Math.max(0,Math.floor(x1*resScale));sy=Math.max(0,Math.floor(y1*resScale));
    scw=Math.max(1,Math.min(source.cw-sx,Math.ceil(boxW*resScale)));
    sch=Math.max(1,Math.min(source.ch-sy,Math.ceil(boxH*resScale)));
  }
  const crop=document.createElement('canvas');
  crop.width=scw;crop.height=sch;
  const cctx=crop.getContext('2d');
  cctx.imageSmoothingEnabled=false;
  if(mode==='brush'){
    cctx.drawImage(drag.previewCanvas,sx,sy,scw,sch,0,0,scw,sch);
  }else{
    cctx.drawImage(source.canvas,sx,sy,scw,sch,0,0,scw,sch);
  }
  const dataUrl=crop.toDataURL('image/png');
  const localPoints=mode==='brush'?drag.points.map((v,idx)=>v-(idx%2===0?x1:y1)):null;
  const eraseBrush=mode==='brush'?Math.max(brushDia,source.effect==='pixelate'?Math.max(source.sw/source.cols,source.sh/source.rows):0):0;
  const id='mosaic-'+crypto.randomUUID();
  mosaicCommit=mosaicCommit.then(()=>new Promise(resolve=>{
    const img=new Image();
    img.onload=async()=>{
      editor.updateState({
        annotations:{[id]:{id,name:'Image',image:img,x:x1,y:y1,width:boxW,height:boxH,opacity:1,_mosaicPoints:localPoints,_mosaicBrush:eraseBrush}},
        selectionsIds:[],
        isDesignState:true
      });
      await nextFrame();
      try{previewNode.destroy();layer.batchDraw();}catch{}
      resolve();
    };
    img.onerror=()=>{try{previewNode.destroy();layer.batchDraw();}catch{}resolve();};
    img.src=dataUrl;
  }));
}
function closeMenus(){
  document.querySelectorAll('.popup').forEach(menu=>menu.hidden=true);
  document.querySelectorAll('[data-panel-toggle]').forEach(button=>button.setAttribute('aria-expanded','false'));
  syncButtons();
}
function chooseTool(tool){
  if(!ready||busy)return;
  finishText();
  textSelection=null;activeSelectionIds=[];
  // 在多个操作工具间直接切换时沿用最初进入操作模式前的 snapshot，
  // 这样点「应用」可保留全部修改（且可 Ctrl+Z），点「取消」则能干净回退到初始状态。
  const session=operationTools[tool]
    ?(toolSession?.tool===tool?toolSession:{tool,returnTool:toolSession?.returnTool||activeTool,snapshot:toolSession?.snapshot||null})
    :null;
  toolSession=session;
  activeTool=tool;closeMenus();showStatus('');
  const tab=toolTabs[tool];
  document.body.dataset.mode=tab==='Annotate'?'annotate':tool==='Crop'?'crop':tool==='Rotate'?'rotate':tab.toLowerCase();
  document.body.dataset.options=String(tab!=='Annotate'||tool==='Image');
  document.querySelectorAll('[data-tool]').forEach(button=>button.setAttribute('aria-pressed',String(button.dataset.tool===tool)));
  if(shapeMeta[tool]){
    lastShapeTool=tool;
    document.getElementById('shapesLabel').textContent=shapeMeta[tool].label;
    document.getElementById('shapesIcon').querySelector('use').setAttribute('href',shapeMeta[tool].icon);
  }
  document.getElementById('shapes').setAttribute('aria-pressed',String(!!shapeMeta[tool]));
  document.getElementById('style').setAttribute('aria-pressed',document.body.dataset.options);
  document.body.dataset.operation=String(!!session);
  document.getElementById('toolNavigation').hidden=!session;
  document.getElementById('toolTitle').textContent=operationTools[tool]||'';
  cancelEraseMarquee();
  cancelMosaicDrag();
  hideMosaicCursor();
  if(tool!=='Mosaic')mosaicSourceCache=null;
  if(canvasStage?.content)canvasStage.content.style.cursor='';
  // 切换工具只更新编辑器状态，保留图片、标注和撤销历史。
  editor.updateState(state=>{
    if(session&&!session.snapshot){
      session.snapshot=Object.fromEntries(operationFields.map(key=>[key,state[key]]));
    }
    return {tabId:tab,toolId:(tool==='Text'||tool==='Erase'||tool==='Mosaic')?'Image':tool,selectionsIds:[],pointerCssIcon:tab==='Annotate'?'crosshair':'default'};
  });
  syncButtons();
  syncDrawingStyle();
  if(tool==='Mosaic')syncMosaicSizeLabel();
  if(tool==='Erase')flashStatus('拖拽框选区域或点击标注一键清除');
  if(tool==='Resize')syncResizeInputs();
}
const MAX_RESIZE_DIM=16000;
let resizeLocked=true,resizePreState=null,resizeDirty=false,resizeLastAxis='w';
async function syncResizeInputs(){
  resizePreState=null;resizeDirty=false;
  const st=await readState();
  const w=Math.round(st?.resize?.width||st?.originalImage?.width||0);
  const h=Math.round(st?.resize?.height||st?.originalImage?.height||0);
  if(w>0)document.getElementById('resizeW').value=String(w);
  if(h>0)document.getElementById('resizeH').value=String(h);
}
function clampResizePair(w,h,axis){
  let clamped=false;
  const ratio=resizeLocked&&origImageSize?.width&&origImageSize?.height?origImageSize.width/origImageSize.height:null;
  if(w>MAX_RESIZE_DIM){w=MAX_RESIZE_DIM;clamped=true;if(ratio)h=Math.max(1,Math.round(w/ratio));}
  if(h>MAX_RESIZE_DIM){h=MAX_RESIZE_DIM;clamped=true;if(ratio)w=Math.max(1,Math.round(h*ratio));}
  if(w<1){w=1;clamped=true;if(ratio)h=Math.max(1,Math.min(MAX_RESIZE_DIM,Math.round(w/ratio)));}
  if(h<1){h=1;clamped=true;if(ratio)w=Math.max(1,Math.min(MAX_RESIZE_DIM,Math.round(h*ratio)));}
  if(w>MAX_RESIZE_DIM){w=MAX_RESIZE_DIM;clamped=true;}
  if(h>MAX_RESIZE_DIM){h=MAX_RESIZE_DIM;clamped=true;}
  return {w,h,clamped};
}
function applyResizeInputs(changedAxis,commit=false){
  resizeLastAxis=changedAxis||resizeLastAxis;
  const wEl=document.getElementById('resizeW'),hEl=document.getElementById('resizeH');
  let w=parseInt(wEl.value,10),h=parseInt(hEl.value,10);
  if(!(w>0)||!(h>0)){
    if(commit&&origImageSize?.width){syncResizeInputs();flashStatus('请输入 1～16000 之间的有效像素尺寸');}
    return;
  }
  if(resizeLocked&&origImageSize?.width&&origImageSize?.height){
    const ratio=origImageSize.width/origImageSize.height;
    if(changedAxis==='w'){h=Math.max(1,Math.round(w/ratio));}
    else if(changedAxis==='h'){w=Math.max(1,Math.round(h*ratio));}
  }
  const fixed=clampResizePair(w,h,changedAxis);
  w=fixed.w;h=fixed.h;
  if(fixed.clamped){
    wEl.value=String(w);hEl.value=String(h);
    flashStatus('尺寸限制在 1～16000 px，已自动调整');
  }else{
    if(changedAxis==='w'&&resizeLocked)hEl.value=String(h);
    else if(changedAxis==='h'&&resizeLocked)wEl.value=String(w);
  }
  if(!resizePreState){
    resizePreState=history?.resize?{...history.resize}:{width:null,height:null,manualChangeDisabled:false};
  }
  if(!commit){
    resizeDirty=true;
    editor.updateState({resize:{width:w,height:h,manualChangeDisabled:false},isDesignState:false});
    return;
  }
  if(!resizeDirty&&history?.resize?.width===w&&history?.resize?.height===h){resizePreState=null;return;}
  const pre=resizePreState;
  resizePreState=null;resizeDirty=false;
  editor.updateState({resize:pre,isDesignState:false});
  editor.updateState({resize:{width:w,height:h,manualChangeDisabled:false},isDesignState:true});
}
async function finishTool(apply){
  const session=toolSession;
  if(!session?.snapshot)return;
  if(apply&&session.tool==='Resize'&&resizeDirty)applyResizeInputs(resizeLastAxis,true);
  else{resizePreState=null;resizeDirty=false;}
  toolSession=null;
  if(!apply){
    // 更新接口会合并对象；在同一批更新中替换完整快照，避免留下新插入的图片或尺寸字段。
    editor.updateState({annotations:null,adjustments:null,resize:null,finetunesProps:null});
    editor.updateState({...session.snapshot,annotations:session.snapshot.annotations||{},isDesignState:false,selectionsIds:[]});
  }
  chooseTool(session.returnTool);
  await nextFrame();
  history=await readState();currentKey=stateKey(history);
  syncButtons();send({action:'dirty',value:currentKey!==baseline});
}
function physicalZoomPercent(){
  if(!canvasStage||!origImageSize?.width||!shownImageSize?.width)return null;
  const dpr=window.devicePixelRatio||1;
  const stageScale=canvasStage.scaleX()||1;
  const ratio=Math.min(
    (shownImageSize.width*stageScale*dpr)/origImageSize.width,
    (shownImageSize.height*stageScale*dpr)/origImageSize.height
  );
  return Math.max(1,Math.round(ratio*100));
}
async function setActualSize(){
  if(!ready||busy)return;
  const state=await readState();
  if(!state?.originalImage?.width||!state?.shownImageDimensions?.width)return;
  origImageSize={width:state.originalImage.width,height:state.originalImage.height};
  shownImageSize={width:state.shownImageDimensions.width,height:state.shownImageDimensions.height};
  const dpr=window.devicePixelRatio||1;
  const scale=state.canvasScale||1;
  const factor=Math.max(0.1,Math.min(10,Math.min(
    origImageSize.width/(shownImageSize.width*scale*dpr),
    origImageSize.height/(shownImageSize.height*scale*dpr)
  )));
  const cx=(state.canvasWidth||0)/2,cy=(state.canvasHeight||0)/2;
  editor.updateState({zoom:{factor,x:cx*(1-factor),y:cy*(1-factor)}});
  await nextFrame();await nextFrame();refreshZoom();scheduleTextBounds();
}
function refreshZoom(){
  const nativeLabel=document.querySelector('.FIE_topbar-zoom-label');
  const pct=physicalZoomPercent();
  document.getElementById('zoom').textContent=pct?pct+'%':(nativeLabel?.textContent||'适应');
  const actualBtn=document.getElementById('actualSize');
  if(actualBtn){
    const nativeDisabled=!nativeLabel||nativeLabel.disabled||nativeLabel.getAttribute('aria-disabled')==='true';
    actualBtn.disabled=busy||!ready||nativeDisabled;
    actualBtn.setAttribute('aria-pressed',String(pct===100));
  }
  document.querySelectorAll('.zoom-controls [data-native]').forEach(button=>{
    const native=document.querySelector(button.dataset.native);
    button.disabled=busy||!ready||!native||native.disabled||native.getAttribute('aria-disabled')==='true';
  });
}
function watchDevicePixelRatio(){
  let currentDpr=window.devicePixelRatio||1;
  const listen=()=>{
    const mq=window.matchMedia('(resolution: '+currentDpr+'dppx)');
    mq.addEventListener('change',()=>{
      const nextDpr=window.devicePixelRatio||1;
      if(Math.abs(nextDpr-currentDpr)>0.001){
        currentDpr=nextDpr;
        if(canvasStage){
          canvasStage.getLayers().forEach(layer=>{
            layer.getCanvas().setPixelRatio(nextDpr);
            layer.batchDraw();
          });
        }
        refreshZoom();
        scheduleTextBounds();
      }
      listen();
    },{once:true});
  };
  listen();
}

window.startEditor=async function(options){
  document.documentElement.dataset.theme=options.dark?'dark':'light';
  document.getElementById('filename').textContent=options.name;
  const source=new Image();
  await new Promise((resolve,reject)=>{source.onload=resolve;source.onerror=reject;source.src=options.source;});
  const {TABS,TOOLS}=FilerobotImageEditor;
  const palette=options.dark?{
    'accent-primary':'#6fa3dc','accent-primary-active':'#568bc7','bg-primary':'#23262b','bg-primary-active':'#233245',
    'bg-secondary':'#1d2025','txt-primary':'#e7eaf0','txt-secondary':'#a6b0bc',
    'icons-primary':'#c6ced8','icons-secondary':'#8f99a6','borders-secondary':'#333940','borders-primary':'#3a4048'
  }:{
    'accent-primary':'#3b6eb5','accent-primary-active':'#315fa0','bg-primary-active':'#eef4fb','bg-secondary':'#f0f1f3',
    'icons-primary':'#536172','icons-secondary':'#65717f','borders-secondary':'#e5e9ef','borders-primary':'#dce2ea'
  };
  editor=new FilerobotImageEditor(document.getElementById('editor'),{
    // Direct draw when no filters/finetunes are active; export stays bit-exact at original pixel size.
    source,useBackendTranslations:false,useCloudimage:false,savingPixelRatio:1,previewPixelRatio:window.devicePixelRatio,
    removeSaveButton:true,observePluginContainerSize:true,avoidChangesNotSavedAlertOnLeave:true,
    useZoomPresetsMenu:false,
    defaultSavedImageType:'png',defaultTabId:TABS.ANNOTATE,defaultToolId:TOOLS.RECT,
    tabsIds:[TABS.ANNOTATE,TABS.ADJUST,TABS.RESIZE,TABS.FINETUNE,TABS.FILTERS],
    annotationsCommon:{fill:'transparent',stroke:'#d64c46',strokeWidth:4,lineCap:'round',lineJoin:'round'},
    Arrow:{strokeWidth:4,fill:'#d64c46',lineCap:'round',lineJoin:'round',pointerLength:14,pointerWidth:14},
    Pen:{strokeWidth:4,fill:'transparent',lineCap:'round',lineJoin:'round',tension:0.35,selectAnnotationAfterDrawing:false},
    Line:{strokeWidth:4,fill:'transparent',lineCap:'round',lineJoin:'round'},
    Rect:{fill:'transparent'},Ellipse:{fill:'transparent'},Polygon:{fill:'transparent'},
    Text:{text:'',...textStyle,fonts:['Microsoft YaHei'],stroke:'transparent',strokeWidth:0},
    Rotate:{angle:90,componentType:'buttons'},
    theme:{typography:{fontFamily:'"Segoe UI","Microsoft YaHei",sans-serif'},palette},
    translations:window.editorTranslations,
    onSave:()=>window.submit('save'),
    onModify:state=>{history=state;activeSelectionIds=state.selectionsIds||[];if(state.isResetted)mosaicSourceCache=null;if(state.originalImage?.width)origImageSize={width:state.originalImage.width,height:state.originalImage.height};if(state.shownImageDimensions?.width)shownImageSize={width:state.shownImageDimensions.width,height:state.shownImageDimensions.height};currentKey=stateKey(state);syncButtons();syncDrawingStyle(state);requestAnimationFrame(refreshZoom);if(ready)send({action:'dirty',value:currentKey!==baseline});}
  });
  editor.render();
  let current;
  for(let attempt=0;attempt<100;attempt++){
    try{current=editor.getCurrentImgData();if(current.imageData.width>0&&current.imageData.height>0)break;}catch{}
    await new Promise(resolve=>setTimeout(resolve,50));
  }
  if(!current?.imageData?.width)throw new Error('编辑画布加载超时');
  baseline=stateKey(current.designState);
  history=await readState();
  if(history.originalImage?.width)origImageSize={width:history.originalImage.width,height:history.originalImage.height};
  if(history.shownImageDimensions?.width)shownImageSize={width:history.shownImageDimensions.width,height:history.shownImageDimensions.height};
  canvasStage=history.designLayer.getStage();
  styleRotaterHandle();
  const syncLiveSelection=()=>readState().then(st=>{activeSelectionIds=st?.selectionsIds||[];styleRotaterHandle();syncButtons();syncDrawingStyle(st);});
  canvasStage.on('dragmove',scheduleTextBounds);
  canvasStage.on('mouseup touchend click tap',()=>requestAnimationFrame(syncLiveSelection));
  canvasStage.on('wheel',()=>{requestAnimationFrame(()=>{refreshZoom();scheduleTextBounds();});});
  ready=true;chooseTool('Rect');showStatus('');
  const zoomBar=document.querySelector('.FIE_topbar');
  if(zoomBar)new MutationObserver(()=>{requestAnimationFrame(()=>{refreshZoom();scheduleTextBounds();});}).observe(zoomBar,{subtree:true,childList:true,characterData:true,attributes:true,attributeFilter:['disabled','aria-disabled']});
  const canvasBox=document.querySelector('#editor .FIE_canvas-container');
  if(canvasBox)new ResizeObserver(()=>{requestAnimationFrame(()=>requestAnimationFrame(()=>{refreshZoom();repositionTextInput();paintTextBounds();}));}).observe(canvasBox);
  watchDevicePixelRatio();
  refreshZoom();
  send({action:'ready'});
};

window.imageBounds=function(){
  if(!canvasStage)return null;
  const layer=canvasStage.findOne('#FIE_design-layer');
  if(!layer)return null;
  const transform=layer.getAbsoluteTransform();
  const {clipX:x,clipY:y,clipWidth:width,clipHeight:height}=layer.attrs;
  if(!(width>0&&height>0))return null;
  const points=[[x,y],[x+width,y],[x,y+height],[x+width,y+height]].map(([x,y])=>transform.point({x,y}));
  const left=Math.min(...points.map(p=>p.x)),top=Math.min(...points.map(p=>p.y));
  const bounds=canvasStage.container().getBoundingClientRect();
  return [bounds.x+left,bounds.y+top,Math.max(...points.map(p=>p.x))-left,Math.max(...points.map(p=>p.y))-top];
};

window.submit=async function(action){
  if(!ready||busy){send({action:'actionFailed',request:action});return;}
  cancelMosaicDrag();
  const toolCompletion=finishTool(true);
  busy=true;closeMenus();document.body.classList.add('busy');syncButtons();showStatus(action==='copy'?'正在复制…':'正在保存…');
  try{
    await toolCompletion;
    await finishText();
    await mosaicCommit;
    await document.fonts.ready;
    const result=editor.getCurrentImgData({extension:'png'},1);
    submitted=currentKey||stateKey(result.designState);
    send({action:action==='finish'?'save':action,closeAfterSave:action==='finish',data:result.imageData.imageBase64});
  }catch(error){window.completeAction({success:false,message:'无法导出图片，请重试。'});send({action:'actionFailed',request:action});}
};

window.completeAction=function(result){
  busy=false;document.body.classList.remove('busy');syncButtons();
  if(result.success&&result.saved){baseline=submitted;send({action:'dirty',value:false});}
  if(result.name)document.getElementById('filename').textContent=result.name;
  showStatus(result.message,!result.success);
};

document.querySelectorAll('[data-action]').forEach(button=>button.addEventListener('click',async()=>{
  if(button.dataset.action==='ocr'){
    closeMenus();
    if(!ready||busy||ocrBusy)return;
    ocrBusy=true;
    try{
      cancelMosaicDrag();
      await finishText();await mosaicCommit;
      if(currentKey!==baseline||toolSession){
        await finishTool(true);
        const result=editor.getCurrentImgData({extension:'png'},1);
        if(!result?.imageData?.imageBase64)throw new Error('empty export');
        send({action:'ocr',data:result.imageData.imageBase64});
        return;
      }
      send({action:'ocr'});
    }catch{
      showStatus('无法导出当前画布用于识别，请重试',true);
    }finally{
      setTimeout(()=>{ocrBusy=false;},450);
    }
    return;
  }
  window.submit(button.dataset.action);
}));
document.querySelectorAll('[data-color]').forEach(button=>button.addEventListener('click',()=>activeTool==='Text'?updateTextStyle({fill:button.dataset.color}):updateDrawingStyle({stroke:button.dataset.color})));
document.querySelectorAll('[data-size]').forEach(button=>button.addEventListener('click',()=>updateTextStyle({fontSize:Number(button.dataset.size)})));
document.getElementById('textBold').addEventListener('click',()=>updateTextStyle({fontStyle:(textStyle.fontStyle||'').includes('bold')?'normal':'bold'}));
document.querySelectorAll('[data-width]').forEach(button=>button.addEventListener('click',()=>updateDrawingStyle({strokeWidth:Number(button.dataset.width)})));
document.querySelectorAll('[data-tool]').forEach(button=>button.addEventListener('click',()=>chooseTool(button.dataset.tool)));
document.querySelectorAll('[data-panel-toggle]').forEach(button=>button.addEventListener('click',()=>{
  if(!ready||busy)return;
  button.blur();
  if(button.id==='shapes'&&!shapeMeta[activeTool]){
    chooseTool(lastShapeTool);
    return;
  }
  const menu=document.getElementById(button.dataset.panelToggle),open=menu.hidden;
  closeMenus();menu.hidden=!open;button.setAttribute('aria-expanded',String(open));refreshZoom();
  syncButtons();
}));
document.querySelectorAll('[data-native]').forEach(button=>button.addEventListener('click',async()=>{
  if(button.hasAttribute('data-flip')){
    const previous=activeTool;chooseTool('Crop');await nextFrame();
    clickNative(button.dataset.native);await nextFrame();chooseTool(previous);
  }else clickNative(button.dataset.native);
  if(!button.hasAttribute('data-keep-menu'))closeMenus();
  await nextFrame();await nextFrame();refreshZoom();scheduleTextBounds();
}));
document.getElementById('undo').addEventListener('click',()=>changeHistory(false));
document.getElementById('redo').addEventListener('click',()=>changeHistory(true));
document.getElementById('actualSize').addEventListener('click',setActualSize);
document.getElementById('toolBack').addEventListener('click',()=>finishTool(false));
document.getElementById('toolApply').addEventListener('click',()=>finishTool(true));
document.getElementById('style').addEventListener('click',event=>{
  document.body.dataset.options=String(document.body.dataset.options!=='true');
  event.currentTarget.setAttribute('aria-pressed',document.body.dataset.options);
  closeMenus();syncButtons();
  requestAnimationFrame(()=>requestAnimationFrame(()=>{refreshZoom();repositionTextInput();paintTextBounds();}));
});
function syncMosaicSizeLabel(){
  const isBox=mosaicStyle.mode==='box';
  const isBlur=mosaicStyle.effect==='blur';
  const label=document.getElementById('mosaicSizeLabel');
  if(label)label.textContent=isBox?(isBlur?'模糊度':'颗粒'):'粗细';
  const names=isBox?(isBlur?['轻','中','重']:['细','中','粗']):['细','中','粗'];
  document.querySelectorAll('[data-mosaic-size]').forEach((b,i)=>{
    const t=names[i]||names[1];
    b.title=t;b.setAttribute('aria-label',t);
  });
}
document.querySelectorAll('[data-mosaic-mode]').forEach(btn=>btn.addEventListener('click',()=>{
  mosaicStyle.mode=btn.dataset.mosaicMode;
  document.querySelectorAll('[data-mosaic-mode]').forEach(b=>b.setAttribute('aria-pressed',String(b===btn)));
  syncMosaicSizeLabel();
  hideMosaicCursor();
  if(canvasStage?.content)canvasStage.content.style.cursor=mosaicStyle.mode==='box'?'crosshair':'';
}));
document.querySelectorAll('[data-mosaic-effect]').forEach(btn=>btn.addEventListener('click',()=>{
  mosaicStyle.effect=btn.dataset.mosaicEffect;
  mosaicSourceCache=null;
  document.querySelectorAll('[data-mosaic-effect]').forEach(b=>b.setAttribute('aria-pressed',String(b===btn)));
  syncMosaicSizeLabel();
}));
document.querySelectorAll('[data-mosaic-size]').forEach(btn=>btn.addEventListener('click',()=>{
  mosaicStyle.size=Number(btn.dataset.mosaicSize);
  mosaicSourceCache=null;
  document.querySelectorAll('[data-mosaic-size]').forEach(b=>b.setAttribute('aria-pressed',String(b===btn)));
}));
document.querySelectorAll('[data-fill-mode]').forEach(btn=>btn.addEventListener('click',()=>updateDrawingStyle({fillMode:btn.dataset.fillMode})));
document.getElementById('radiusRange').addEventListener('input',e=>previewSliderStyle({cornerRadius:Number(e.target.value)}));
document.getElementById('radiusRange').addEventListener('change',e=>commitSliderStyle({cornerRadius:Number(e.target.value)}));
document.getElementById('opacityRange').addEventListener('input',e=>previewSliderStyle({opacity:Math.max(0.05,(100-Number(e.target.value))/100)}));
document.getElementById('opacityRange').addEventListener('change',e=>commitSliderStyle({opacity:Math.max(0.05,(100-Number(e.target.value))/100)}));
document.querySelectorAll('[data-crop-ratio]').forEach(btn=>btn.addEventListener('click',()=>{
  const key=btn.dataset.cropRatio;
  document.querySelectorAll('[data-crop-ratio]').forEach(b=>b.setAttribute('aria-pressed',String(b===btn)));
  const ratio=key==='custom'?'custom':key==='original'?'original':key==='1'?1:key==='4/3'?4/3:16/9;
  const titleKey=key==='custom'?'custom':key==='original'?'original':key==='1'?'square':key==='4/3'?'classicTv':'cinemascope';
  editor.updateState(state=>({adjustments:{...state.adjustments,crop:{...state.adjustments?.crop,ratio,ratioTitleKey:titleKey}}}));
}));
document.getElementById('rotateLeft').addEventListener('click',()=>{
  editor.updateState(state=>({adjustments:{...state.adjustments,rotation:((state.adjustments?.rotation||0)-90)%360},isDesignState:true}));
  requestAnimationFrame(()=>requestAnimationFrame(refreshZoom));
});
document.getElementById('rotateRight').addEventListener('click',()=>{
  editor.updateState(state=>({adjustments:{...state.adjustments,rotation:((state.adjustments?.rotation||0)+90)%360},isDesignState:true}));
  requestAnimationFrame(()=>requestAnimationFrame(refreshZoom));
});
document.getElementById('flipX').addEventListener('click',()=>{
  editor.updateState(state=>({adjustments:{...state.adjustments,isFlippedX:!state.adjustments?.isFlippedX},isDesignState:true}));
});
document.getElementById('flipY').addEventListener('click',()=>{
  editor.updateState(state=>({adjustments:{...state.adjustments,isFlippedY:!state.adjustments?.isFlippedY},isDesignState:true}));
});
document.getElementById('resizeW').addEventListener('input',()=>applyResizeInputs('w',false));
document.getElementById('resizeH').addEventListener('input',()=>applyResizeInputs('h',false));
document.getElementById('resizeW').addEventListener('change',()=>applyResizeInputs('w',true));
document.getElementById('resizeH').addEventListener('change',()=>applyResizeInputs('h',true));
document.getElementById('resizeLock').addEventListener('click',e=>{
  resizeLocked=!resizeLocked;
  e.currentTarget.setAttribute('aria-pressed',String(resizeLocked));
  e.currentTarget.querySelector('use').setAttribute('href',resizeLocked?'#i-lock':'#i-unlock');
  e.currentTarget.blur();
});
document.getElementById('resizeReset').addEventListener('click',async e=>{
  e.currentTarget.blur();
  if(!origImageSize?.width)return;
  document.getElementById('resizeW').value=String(origImageSize.width);
  document.getElementById('resizeH').value=String(origImageSize.height);
  editor.updateState({resize:{width:null,height:null,manualChangeDisabled:false},isDesignState:true});
  await nextFrame();await nextFrame();refreshZoom();
});
document.getElementById('pickInsertImage').addEventListener('click',()=>document.getElementById('insertImageFile').click());
document.getElementById('insertImageFile').addEventListener('change',async e=>{
  const file=e.target.files?.[0];e.target.value='';
  if(!file)return;
  const url=URL.createObjectURL(file);
  const img=new Image();
  img.onload=async()=>{
    URL.revokeObjectURL(url);
    const st=await readState();
    const sw=st?.shownImageDimensions?.width||400,sh=st?.shownImageDimensions?.height||300;
    const scale=Math.min(1,(sw*0.45)/img.naturalWidth,(sh*0.45)/img.naturalHeight);
    const w=Math.max(24,Math.round(img.naturalWidth*scale)),h=Math.max(24,Math.round(img.naturalHeight*scale));
    const id='image-'+crypto.randomUUID();
    const opacity=Math.max(0.05,(100-Number(document.getElementById('imageOpacityRange').value))/100);
    editor.updateState({annotations:{[id]:{id,name:'Image',image:img,x:Math.round((sw-w)/2),y:Math.round((sh-h)/2),width:w,height:h,opacity}},selectionsIds:[id],isDesignState:true});
    activeSelectionIds=[id];syncButtons();
  };
  img.onerror=()=>{URL.revokeObjectURL(url);showStatus('无法读取所选图片，请换一张重试',true);};
  img.src=url;
});
document.getElementById('imageOpacityRange').addEventListener('input',e=>{
  const t=Number(e.target.value);
  document.getElementById('imageOpacityValue').textContent=t+'%';
  const opacity=Math.max(0.05,(100-t)/100);
  editor.updateState(state=>{
    const ids=state.selectionsIds||[];
    const annotations={...state.annotations};let changed=false;
    for(const id of ids)if(annotations[id]?.name==='Image'){annotations[id]={...annotations[id],opacity};changed=true;}
    return changed?{annotations,isDesignState:false}:{};
  });
});
document.getElementById('imageOpacityRange').addEventListener('change',e=>{
  const opacity=Math.max(0.05,(100-Number(e.target.value))/100);
  editor.updateState(state=>{
    const ids=state.selectionsIds||[];
    const annotations={...state.annotations};let changed=false;
    for(const id of ids)if(annotations[id]?.name==='Image'){annotations[id]={...annotations[id],opacity};changed=true;}
    return changed?{annotations,isDesignState:true}:{};
  });
});
document.getElementById('duplicateSelected').addEventListener('click',duplicateSelectedAnnotations);
document.getElementById('deleteSelected').addEventListener('click',deleteSelectedAnnotations);
const compareBtn=document.getElementById('compare');
compareBtn.addEventListener('pointerdown',()=>{compareBtn.classList.add('comparing');document.querySelector('.FIE_topbar-center-options button[title="查看原图"]')?.dispatchEvent(new MouseEvent('mousedown',{bubbles:true}));});
const endCompare=()=>{compareBtn.classList.remove('comparing');document.dispatchEvent(new MouseEvent('mouseup',{bubbles:true}));};
compareBtn.addEventListener('pointerup',endCompare);
compareBtn.addEventListener('pointercancel',endCompare);
compareBtn.addEventListener('pointerleave',endCompare);
document.addEventListener('pointerdown',event=>{
  if(!event.target.closest('.popup,[data-panel-toggle]'))closeMenus();
  if((textSession||activeTool==='Text')&&!event.target.closest('.text-input,#drawingStyle'))finishText();
});
document.getElementById('drawingStyle').addEventListener('mousedown',event=>{
  if(textSession&&event.button===0)event.preventDefault();
});
document.getElementById('textBounds').addEventListener('pointerdown',startTextResize);
document.getElementById('textBounds').addEventListener('pointermove',moveTextResize);
document.getElementById('textBounds').addEventListener('pointerup',()=>finishTextResize());
document.getElementById('textBounds').addEventListener('pointercancel',()=>finishTextResize(true));
document.getElementById('textBounds').addEventListener('lostpointercapture',()=>finishTextResize(true));
document.getElementById('editor').addEventListener('contextmenu',event=>{
  if(event.target.closest('.konvajs-content'))event.preventDefault();
},true);
document.getElementById('editor').addEventListener('mousedown',event=>{
  if(!ready||busy||!event.target.closest('.konvajs-content'))return;
  // Block right-click / middle-click from drawing annotations (standard desktop editor behavior).
  if(event.button!==0){
    event.preventDefault();event.stopImmediatePropagation();
    if(event.button===2){
      if(mosaicDrag){cancelMosaicDrag();return;}
      if(eraseDrag){cancelEraseMarquee();return;}
      if(textSelection||activeSelectionIds.length){
        textSelection=null;activeSelectionIds=[];
        editor.updateState({selectionsIds:[]});paintTextBounds();syncButtons();
      }
    }
    return;
  }
  if(activeTool==='Mosaic'){
    event.preventDefault();event.stopImmediatePropagation();
    startMosaicDrag(event);return;
  }
  if(activeTool==='Erase'){
    event.preventDefault();event.stopImmediatePropagation();
    startEraseMarquee(event);return;
  }
  if(activeTool==='Text'){
    const bounds=canvasStage.container().getBoundingClientRect(),point={x:event.clientX-bounds.x,y:event.clientY-bounds.y};
    const hit=canvasStage.getIntersection(point);
    textPointer=null;
    const node=textNodeAtPoint(canvasStage,point);
    if(node){
      event.preventDefault();
      const alreadySelected=textSelection===node.id();
      node.draggable(true);
      textSelection=node.id();
      readState().then(st=>{syncDrawingStyle(st);syncButtons();paintTextBounds();});
      textPointer={x:event.clientX,y:event.clientY,node,alreadySelected};
      return;
    }
    if(hit?.attrs.draggable||hit?.findAncestor('Transformer'))return;
    event.preventDefault();event.stopImmediatePropagation();beginText(event);
    return;
  }
  if(drawingTools.has(activeTool)&&canvasStage){
    const bounds=canvasStage.container().getBoundingClientRect(),point={x:event.clientX-bounds.x,y:event.clientY-bounds.y};
    const hit=canvasStage.getIntersection(point);
    if(hit?.attrs.draggable||hit?.findAncestor('Transformer'))return;
    const ib=window.imageBounds();
    if(ib&&(event.clientX<ib[0]||event.clientX>ib[0]+ib[2]||event.clientY<ib[1]||event.clientY>ib[1]+ib[3])){
      event.preventDefault();event.stopImmediatePropagation();
      if(activeSelectionIds.length){
        activeSelectionIds=[];editor.updateState({selectionsIds:[]});syncButtons();
      }
    }
  }
},true);
document.addEventListener('focusin',event=>{
  if(textSession&&event.target!==textSession.input&&event.target?.closest?.('#editor')){
    event.stopImmediatePropagation();
    textSession.input.focus({preventScroll:true});
  }
},true);
window.addEventListener('mousemove',event=>{
  if(mosaicDrag){moveMosaicDrag(event);updateMosaicCursor(event);return;}
  if(activeTool==='Mosaic'){updateMosaicCursor(event);return;}
  if(eraseDrag){moveEraseMarquee(event);return;}
  if(activeTool==='Text'&&!textResize&&canvasStage&&event.target?.closest?.('.konvajs-content')){
    if(textSession){canvasStage.content.style.cursor='default';return;}
    const bounds=canvasStage.container().getBoundingClientRect();
    const hit=textNodeAtPoint(canvasStage,{x:event.clientX-bounds.x,y:event.clientY-bounds.y});
    if(hit){canvasStage.content.style.cursor='move';return;}
    const ib=window.imageBounds();
    const inside=!ib||(event.clientX>=ib[0]&&event.clientX<=ib[0]+ib[2]&&event.clientY>=ib[1]&&event.clientY<=ib[1]+ib[3]);
    canvasStage.content.style.cursor=inside?'text':'default';
  }
},true);
window.addEventListener('mouseup',event=>{
  if(event.button===0)mosaicPointerDown=false;
  if(mosaicDrag&&event.button===0){finishMosaicDrag();return;}
  if(eraseDrag&&event.button===0)finishEraseMarquee();
},true);
document.addEventListener('mouseleave',hideMosaicCursor);
document.getElementById('editor').addEventListener('mouseup',event=>{
  if(activeTool==='Text'&&textPointer){
    const {x,y,node,alreadySelected}=textPointer;
    const moved=Math.hypot(event.clientX-x,event.clientY-y)>=4;
    if(!moved)node.stopDrag();
    textPointer=null;
    if(!moved&&alreadySelected){event.preventDefault();event.stopImmediatePropagation();beginText(event);}
    else{paintTextBounds();syncButtons();}
  }
},true);
document.getElementById('editor').addEventListener('dblclick',event=>{
  if(activeTool==='Text'&&event.target.closest('.konvajs-content')){
    event.stopImmediatePropagation();
    const bounds=canvasStage.container().getBoundingClientRect(),point={x:event.clientX-bounds.x,y:event.clientY-bounds.y};
    const node=textNodeAtPoint(canvasStage,point);
    if(node)beginText(event);
  }
},true);
document.addEventListener('keydown',event=>{
  if(busy){event.preventDefault();event.stopImmediatePropagation();return;}
  if(mosaicDrag&&event.key==='Escape'){
    event.preventDefault();event.stopImmediatePropagation();cancelMosaicDrag();return;
  }
  if(eraseDrag&&event.key==='Escape'){
    event.preventDefault();event.stopImmediatePropagation();cancelEraseMarquee();return;
  }
  if(textResize&&event.key==='Escape'){
    event.preventDefault();event.stopImmediatePropagation();finishTextResize(true);return;
  }
  const menu=document.querySelector('.popup:not([hidden])');
  if(textSession&&!menu&&!event.isComposing&&event.keyCode!==229&&(event.key==='Escape'||(event.key==='Enter'&&!event.shiftKey))){
    event.preventDefault();event.stopImmediatePropagation();finishText(event.key==='Escape');return;
  }
  if(menu&&['Escape','ArrowDown','ArrowUp'].includes(event.key)){
    event.preventDefault();event.stopImmediatePropagation();
    if(event.key==='Escape'){
      const trigger=document.querySelector('[data-panel-toggle="'+menu.id+'"]');closeMenus();trigger.focus();
    }else{
      const items=[...menu.querySelectorAll('button')],index=items.indexOf(document.activeElement),step=event.key==='ArrowDown'?1:-1;
      items[(index+step+items.length)%items.length].focus();
    }
    return;
  }
  if(toolSession&&event.key==='Escape'&&!document.querySelector('.SfxModal-Wrapper [role="dialog"],.FIE_crop-presets-menu')){
    event.preventDefault();event.stopImmediatePropagation();finishTool(false);return;
  }
  const typing=Boolean(event.target&&typeof event.target.closest==='function'&&event.target.closest('input,textarea,[contenteditable="true"]'));
  if(toolSession&&!typing&&!event.ctrlKey&&!event.metaKey&&!event.altKey&&event.key==='Enter'&&!document.querySelector('.SfxModal-Wrapper [role="dialog"],.FIE_crop-presets-menu')){
    event.preventDefault();event.stopImmediatePropagation();finishTool(true);return;
  }
  if(!typing&&!event.ctrlKey&&!event.metaKey&&!event.altKey&&(event.key==='ArrowLeft'||event.key==='ArrowRight')){
    const mode=document.body.dataset.mode;
    if(mode==='filters'){
      const items=[...document.querySelectorAll('#editor .FIE_filters-item')];
      if(items.length){
        event.preventDefault();event.stopImmediatePropagation();
        const cur=items.findIndex(el=>el.getAttribute('aria-selected')==='true');
        const step=event.key==='ArrowRight'?1:-1;
        const next=items[(cur<0?0:cur+step+items.length)%items.length];
        next.click();
        next.scrollIntoView({behavior:'smooth',inline:'center',block:'nearest'});
        return;
      }
    }else if(mode==='finetune'&&!event.target?.closest('.SfxSlider-root')){
      const items=[...document.querySelectorAll('#editor .FIE_tools-bar [aria-selected]')];
      if(items.length){
        event.preventDefault();event.stopImmediatePropagation();
        const cur=items.findIndex(el=>el.getAttribute('aria-selected')==='true');
        const step=event.key==='ArrowRight'?1:-1;
        items[(cur<0?0:cur+step+items.length)%items.length].click();
        return;
      }
    }
  }
  if(!typing&&!event.ctrlKey&&!event.metaKey&&!event.altKey){
    if(event.key==='Delete'||event.key==='Backspace'){
      event.preventDefault();event.stopImmediatePropagation();deleteSelectedAnnotations();return;
    }
    if(event.key==='Escape'){
      readState().then(st=>{
        if(textSelection||st?.selectionsIds?.length){
          textSelection=null;activeSelectionIds=[];editor.updateState({selectionsIds:[]});paintTextBounds();syncButtons();
        }
      });
      return;
    }
    if(['ArrowUp','ArrowDown','ArrowLeft','ArrowRight'].includes(event.key)){
      const step=event.shiftKey?10:1;
      const dx=event.key==='ArrowLeft'?-step:event.key==='ArrowRight'?step:0;
      const dy=event.key==='ArrowUp'?-step:event.key==='ArrowDown'?step:0;
      readState().then(st=>{
        if(textSelection||st?.selectionsIds?.length)nudgeSelectedAnnotations(dx,dy);
      });
      return;
    }
  }
  if(!(event.ctrlKey||event.metaKey))return;
  const key=event.key.toLowerCase();
  if(!typing&&(key==='z'||key==='y')){
    event.preventDefault();event.stopImmediatePropagation();changeHistory(key==='y'||event.shiftKey);return;
  }
  if(!typing&&key==='c'&&!event.shiftKey){
    event.preventDefault();event.stopImmediatePropagation();copySelectedAnnotations();return;
  }
  if(!typing&&key==='v'&&!event.shiftKey){
    if(copiedAnnotations.length){event.preventDefault();event.stopImmediatePropagation();pasteCopiedAnnotations();return;}
  }
  if(!typing&&key==='d'){
    event.preventDefault();event.stopImmediatePropagation();duplicateSelectedAnnotations();return;
  }
  if(!typing&&key==='0'){event.preventDefault();event.stopImmediatePropagation();clickNative('.FIE_topbar-zoom-label');requestAnimationFrame(()=>requestAnimationFrame(refreshZoom));return;}
  if(!typing&&key==='1'){event.preventDefault();event.stopImmediatePropagation();setActualSize();return;}
  if(!typing&&(key==='='||key==='+')){event.preventDefault();event.stopImmediatePropagation();clickNative('.FIE_topbar-zoom-in-btn');requestAnimationFrame(()=>requestAnimationFrame(refreshZoom));return;}
  if(!typing&&key==='-'){event.preventDefault();event.stopImmediatePropagation();clickNative('.FIE_topbar-zoom-out-btn');requestAnimationFrame(()=>requestAnimationFrame(refreshZoom));return;}
  let action;
  if(key==='s')action=event.shiftKey?'saveAs':'save';
  if(key==='c'&&event.shiftKey)action='copy';
  if(action){event.preventDefault();event.stopImmediatePropagation();window.submit(action);}
},true);
window.addEventListener('mouseup',endRotateCursor,true);
window.addEventListener('touchend',endRotateCursor,true);
window.addEventListener('blur',()=>{endRotateCursor();cancelEraseMarquee();cancelMosaicDrag();hideMosaicCursor();});
window.addEventListener('resize',()=>{requestAnimationFrame(()=>{repositionTextInput();paintTextBounds();refreshZoom();requestAnimationFrame(()=>{repositionTextInput();paintTextBounds();refreshZoom();});});});
window.addEventListener('error',event=>send({action:'error',message:'图片编辑器加载失败，请关闭后重试。',detail:String(event.error?.stack||event.message)}));
window.addEventListener('unhandledrejection',event=>send({action:'error',message:'无法打开这张图片，请关闭后重试。',detail:String(event.reason?.stack||event.reason)}));
