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
let textResize,textBoundsFrame;
let toolSession,ocrBusy=false;
const operationTools={Crop:'裁剪',Rotate:'旋转',Resize:'调整尺寸',Brightness:'调色',Filters:'滤镜',Image:'插入图片'};
const operationFields=['annotations','adjustments','resize','finetunes','finetunesProps','filter',
  'pastDesignStates','futureDesignStates','hasUndo','hasRedo','isResetted','haveNotSavedChanges'];
const status=document.getElementById('status');
const stateKey=state=>JSON.stringify([state.annotations,state.adjustments,state.resize,state.finetunes,state.finetunesProps,state.filter],(key,value)=>typeof value==='function'?value.toString():value instanceof HTMLImageElement?value.src:value);
const send=message=>window.chrome.webview.postMessage(message);
const showStatus=(text,error=false)=>{clearTimeout(statusTimer);status.textContent=text;status.classList.toggle('error',error);};
const flashStatus=text=>{showStatus(text);statusTimer=setTimeout(()=>{if(status.textContent===text)showStatus('');},1800);};
const toolTabs={Pen:'Annotate',Arrow:'Annotate',Text:'Annotate',Rect:'Annotate',Ellipse:'Annotate',Polygon:'Annotate',Line:'Annotate',Image:'Annotate',Crop:'Adjust',Rotate:'Adjust',Resize:'Resize',Brightness:'Finetune',Filters:'Filters'};
const nextFrame=()=>new Promise(resolve=>requestAnimationFrame(resolve));
const clickNative=selector=>document.querySelector(selector)?.click();
const readState=()=>new Promise(resolve=>editor.updateState(state=>{resolve(state);return {};}));
async function changeHistory(redo){
  await finishText();
  textSelection=null;
  clickNative(redo?'.FIE_topbar-redo-button':'.FIE_topbar-undo-button');
}

function syncButtons(){
  buttons.forEach(button=>button.disabled=busy||!ready);
  document.getElementById('undo').disabled=busy||!ready||!history.hasUndo;
  document.getElementById('redo').disabled=busy||!ready||!history.hasRedo;
  document.getElementById('style').disabled=busy||!ready||activeTool==='Text'||document.body.dataset.mode!=='annotate';
  document.body.dataset.drawing=String(drawingTools.has(activeTool));
  document.body.dataset.text=String(activeTool==='Text');
  document.body.dataset.imageTool=String(activeTool==='Image');
  const inAnnotate=drawingTools.has(activeTool)||activeTool==='Text';
  document.getElementById('drawingStyle').hidden=!inAnnotate||!!toolSession;
  const showAdvanced=document.body.dataset.options==='true'&&drawingTools.has(activeTool)&&!toolSession;
  document.getElementById('advancedStyleBar').hidden=!showAdvanced;
  document.getElementById('fillControl').hidden=!fillTools.has(activeTool);
  document.getElementById('radiusControl').hidden=activeTool!=='Rect';
  document.getElementById('subToolbar').hidden=document.getElementById('drawingStyle').hidden&&document.getElementById('toolNavigation').hidden;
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
function styleRotaterHandle(){
  const tr=canvasStage?.findOne('#FIE_nodes-transformer');
  const rot=tr?.findOne('.rotater');
  if(!rot||rot._picksnapStyled)return;
  rot._picksnapStyled=true;
  rot.sceneFunc(function(ctx,shape){
    const cx=shape.width()/2,cy=shape.height()/2,r=10;
    const dark=document.documentElement.dataset.theme==='dark';
    const accent=shape.stroke()||(dark?'#5b9be0':'#2463ae');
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
  tr.getLayer()?.batchDraw();
}
function syncDrawingStyle(state){
  const selected=activeTool==='Text'&&textSelection?state?.annotations[textSelection]:state?.selectionsIds?.length===1?state.annotations[state.selectionsIds[0]]:null;
  if(activeTool==='Image'&&selected?.name==='Image'){
    const t=Math.max(0,Math.min(95,Math.round((1-(selected.opacity??1))*100)));
    document.getElementById('imageOpacityRange').value=String(t);
    document.getElementById('imageOpacityValue').textContent=t+'%';
  }
  const style=selected&&drawingTools.has(selected.name)?selected:drawingStyle;
  if(selected?.name==='Text'&&!textSession)Object.assign(textStyle,{fontSize:selected.fontSize,fill:selected.fill});
  document.querySelectorAll('[data-color]').forEach(button=>button.setAttribute('aria-pressed',String(button.dataset.color===(activeTool==='Text'?textStyle.fill:style.stroke))));
  document.querySelectorAll('[data-width]').forEach(button=>button.setAttribute('aria-pressed',String(Number(button.dataset.width)===style.strokeWidth)));
  document.querySelectorAll('[data-size]').forEach(button=>button.setAttribute('aria-pressed',String(Number(button.dataset.size)===textStyle.fontSize)));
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
function updateTextStyle(change){
  Object.assign(textStyle,change);syncDrawingStyle();
  if(textSession){Object.assign(textSession.style,change);resizeTextInput();send({action:'dirty',value:!!textSession.input.value.trim()||currentKey!==baseline});return;}
  editor.updateState(state=>{
    const id=textSelection;
    const annotation=state.annotations[id];
    if(annotation?.name!=='Text')return {};
    const ratio=change.fontSize?change.fontSize/annotation.fontSize:1;
    return {annotations:{[id]:{...change,width:annotation.width*ratio,height:annotation.height*ratio}},isDesignState:true};
  });
}
function paintTextBounds(){
  const frame=document.getElementById('textBounds');
  const node=textSelection&&canvasStage?.findOne('#'+textSelection);
  frame.hidden=!node||!!textSession||activeTool!=='Text'||busy;
  if(frame.hidden)return;
  const bounds=canvasStage.container().getBoundingClientRect(),matrix=node.getAbsoluteTransform().getMatrix().slice();
  matrix[4]+=bounds.x;matrix[5]+=bounds.y;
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
  if(node)Object.assign(textStyle,{fontFamily:annotation.fontFamily,fontSize:annotation.fontSize,fontStyle:annotation.fontStyle,fill:annotation.fill});
  const input=document.createElement('textarea');
  input.className='text-input';input.setAttribute('aria-label','输入文字');input.placeholder='输入文字';input.spellcheck=false;
  input.value=annotation.text||'';
  const matrix=(node||layer).getAbsoluteTransform().getMatrix().slice();
  if(!node){matrix[4]=point.x;matrix[5]=point.y;}
  matrix[4]+=bounds.x;matrix[5]+=bounds.y;
  input.style.transform='matrix('+matrix.join(',')+')';
  textSession={id:node?node.id():'text-'+crypto.randomUUID(),annotation,node,input,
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
  document.body.appendChild(input);resizeTextInput();input.focus();syncDrawingStyle();
  await nextFrame();
  if(request===textRequest&&textSession?.input===input)input.focus();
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
  const base={stroke:drawingStyle.stroke,strokeWidth:drawingStyle.strokeWidth,opacity:drawingStyle.opacity};
  if(fillTools.has(tool))base.fill=drawingStyle.fillMode==='solid'?drawingStyle.stroke:'transparent';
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
      if('stroke' in change){patch.stroke=change.stroke;if(fillTools.has(ann.name)&&ann.fill&&ann.fill!=='transparent')patch.fill=change.stroke;}
      if('strokeWidth' in change)patch.strokeWidth=change.strokeWidth;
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
async function deleteSelectedAnnotations(){
  if(!ready||busy||textSession)return;
  const state=await readState();
  const ids=new Set(state.selectionsIds||[]);
  if(textSelection&&state.annotations?.[textSelection])ids.add(textSelection);
  if(ids.size===0)return;
  const nextAnnotations={...state.annotations};
  for(const id of ids)delete nextAnnotations[id];
  textSelection=null;activeSelectionIds=[];
  // Push pre-delete state to undo stack first, then apply remaining annotations without a second history entry.
  editor.updateState({annotations:null,selectionsIds:[],isDesignState:true});
  await nextFrame();
  editor.updateState({annotations:nextAnnotations,selectionsIds:[],isDesignState:false});
  await nextFrame();
  history=await readState();
  currentKey=stateKey(history);
  send({action:'dirty',value:currentKey!==baseline});
  paintTextBounds();syncButtons();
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
  // 切换工具只更新编辑器状态，保留图片、标注和撤销历史。
  editor.updateState(state=>{
    if(session&&!session.snapshot){
      session.snapshot=Object.fromEntries(operationFields.map(key=>[key,state[key]]));
    }
    return {tabId:tab,toolId:tool==='Text'?'Image':tool,selectionsIds:[],pointerCssIcon:tab==='Annotate'?'crosshair':'default'};
  });
  syncButtons();
  syncDrawingStyle();
  if(tool==='Resize')syncResizeInputs();
}
let resizeLocked=true;
async function syncResizeInputs(){
  const st=await readState();
  const w=Math.round(st?.resize?.width||st?.originalImage?.width||0);
  const h=Math.round(st?.resize?.height||st?.originalImage?.height||0);
  if(w>0)document.getElementById('resizeW').value=String(w);
  if(h>0)document.getElementById('resizeH').value=String(h);
}
function applyResizeInputs(changedAxis){
  const wEl=document.getElementById('resizeW'),hEl=document.getElementById('resizeH');
  let w=parseInt(wEl.value,10),h=parseInt(hEl.value,10);
  if(resizeLocked&&origImageSize?.width&&origImageSize?.height){
    const ratio=origImageSize.width/origImageSize.height;
    if(changedAxis==='w'&&w>0){h=Math.max(1,Math.round(w/ratio));hEl.value=String(h);}
    else if(changedAxis==='h'&&h>0){w=Math.max(1,Math.round(h*ratio));wEl.value=String(w);}
  }
  if(w>0&&h>0)editor.updateState({resize:{width:w,height:h,manualChangeDisabled:false},isDesignState:true});
}
async function finishTool(apply){
  const session=toolSession;
  if(!session?.snapshot)return;
  toolSession=null;
  if(!apply){
    // 更新接口会合并对象；在同一批更新中替换完整快照，避免留下新插入的图片或尺寸字段。
    editor.updateState({annotations:null,adjustments:null,resize:null,finetunesProps:null});
    editor.updateState({...session.snapshot,isDesignState:false,selectionsIds:[]});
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
    'accent-primary':'#5b9be0','accent-primary-active':'#4a87c9','bg-primary':'#23262b','bg-primary-active':'#2c3a4c',
    'bg-secondary':'#1d2025','txt-primary':'#e7eaf0','txt-secondary':'#a6b0bc',
    'icons-primary':'#c6ced8','icons-secondary':'#8f99a6','borders-secondary':'#333940','borders-primary':'#3a4048'
  }:{
    'accent-primary':'#2463ae','accent-primary-active':'#1b5498','bg-primary-active':'#edf4ff','bg-secondary':'#f0f1f3',
    'icons-primary':'#536172','icons-secondary':'#65717f','borders-secondary':'#e5e9ef','borders-primary':'#dce2ea'
  };
  editor=new FilerobotImageEditor(document.getElementById('editor'),{
    // Direct draw when no filters/finetunes are active; export stays bit-exact at original pixel size.
    source,useBackendTranslations:false,useCloudimage:false,savingPixelRatio:1,previewPixelRatio:window.devicePixelRatio,
    removeSaveButton:true,observePluginContainerSize:true,avoidChangesNotSavedAlertOnLeave:true,
    useZoomPresetsMenu:false,
    defaultSavedImageType:'png',defaultTabId:TABS.ANNOTATE,defaultToolId:TOOLS.RECT,
    tabsIds:[TABS.ANNOTATE,TABS.ADJUST,TABS.RESIZE,TABS.FINETUNE,TABS.FILTERS],
    annotationsCommon:{fill:'#d64c46',stroke:'#d64c46',strokeWidth:4},
    Arrow:{strokeWidth:4},Pen:{strokeWidth:4},Line:{strokeWidth:4},
    Rect:{fill:'transparent'},Ellipse:{fill:'transparent'},Polygon:{fill:'transparent'},
    Text:{text:'',...textStyle,fonts:['Microsoft YaHei'],stroke:'transparent',strokeWidth:0},
    Rotate:{angle:90,componentType:'buttons'},
    theme:{typography:{fontFamily:'"Segoe UI","Microsoft YaHei",sans-serif'},palette},
    translations:window.editorTranslations,
    onSave:()=>window.submit('save'),
    onModify:state=>{history=state;activeSelectionIds=state.selectionsIds||[];if(state.originalImage?.width)origImageSize={width:state.originalImage.width,height:state.originalImage.height};if(state.shownImageDimensions?.width)shownImageSize={width:state.shownImageDimensions.width,height:state.shownImageDimensions.height};currentKey=stateKey(state);syncButtons();syncDrawingStyle(state);requestAnimationFrame(refreshZoom);if(ready)send({action:'dirty',value:currentKey!==baseline});}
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
  const toolCompletion=finishTool(true);
  busy=true;closeMenus();document.body.classList.add('busy');syncButtons();showStatus(action==='copy'?'正在复制…':'正在保存…');
  try{
    await toolCompletion;
    await finishText();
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
      if(currentKey!==baseline||toolSession){
        await finishTool(true);await finishText();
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
document.getElementById('resizeW').addEventListener('input',()=>applyResizeInputs('w'));
document.getElementById('resizeH').addEventListener('input',()=>applyResizeInputs('h'));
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
document.getElementById('editor').addEventListener('mousedown',event=>{
  if(activeTool==='Text'&&ready&&!busy&&event.button===0&&event.target.closest('.konvajs-content')){
    const bounds=canvasStage.container().getBoundingClientRect(),point={x:event.clientX-bounds.x,y:event.clientY-bounds.y};
    const hit=canvasStage.getIntersection(point);
    textPointer=null;
    const node=textNodeAtPoint(canvasStage,point);
    if(node){event.preventDefault();textPointer={x:event.clientX,y:event.clientY,node};return;}
    if(hit?.attrs.draggable||hit?.findAncestor('Transformer'))return;
    event.preventDefault();event.stopImmediatePropagation();beginText(event);
  }
},true);
document.getElementById('editor').addEventListener('mouseup',event=>{
  if(activeTool==='Text'&&textPointer){
    const moved=Math.hypot(event.clientX-textPointer.x,event.clientY-textPointer.y)>=4;
    if(!moved)textPointer.node.stopDrag();
    textPointer=null;
    if(!moved){event.preventDefault();event.stopImmediatePropagation();beginText(event);}
  }
},true);
document.getElementById('editor').addEventListener('dblclick',event=>{
  if(activeTool==='Text'&&event.target.closest('.konvajs-content'))event.stopImmediatePropagation();
},true);
document.addEventListener('keydown',event=>{
  if(busy){event.preventDefault();event.stopImmediatePropagation();return;}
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
window.addEventListener('resize',()=>{requestAnimationFrame(()=>{repositionTextInput();paintTextBounds();refreshZoom();requestAnimationFrame(()=>{repositionTextInput();paintTextBounds();refreshZoom();});});});
window.addEventListener('error',event=>send({action:'error',message:'图片编辑器加载失败，请关闭后重试。',detail:String(event.error?.stack||event.message)}));
window.addEventListener('unhandledrejection',event=>send({action:'error',message:'无法打开这张图片，请关闭后重试。',detail:String(event.reason?.stack||event.reason)}));
