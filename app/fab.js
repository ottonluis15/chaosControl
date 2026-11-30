export function floatingButton(el,onClick,onSave){
  let position=[10000,10000],drag=null,ignoreClick=false;
  const clamp=(n,max)=>Math.max(0,Math.min(n,max));
  function bounds(){const pad=12;return {pad,x:Math.max(0,document.documentElement.clientWidth-el.offsetWidth-2*pad),y:Math.max(0,window.innerHeight-el.offsetHeight-2*pad)};}
  const at=(x,y)=>{el.style.left=x+'px';el.style.top=y+'px';};
  function place(){const {pad,x,y}=bounds();at(pad+x*position[0]/10000,pad+y*position[1]/10000);}
  el.addEventListener('pointerdown',e=>{
    if(!e.isPrimary||e.button!==0)return;
    ignoreClick=false;
    const box=el.getBoundingClientRect();
    drag={id:e.pointerId,x:e.clientX,y:e.clientY,left:box.left,top:box.top,moved:false};el.setPointerCapture(e.pointerId);
  });
  el.addEventListener('pointermove',e=>{
    if(drag?.id!==e.pointerId)return;
    const dx=e.clientX-drag.x,dy=e.clientY-drag.y;
    if(!drag.moved && Math.hypot(dx,dy)<6)return;
    drag.moved=true;const b=bounds();at(b.pad+clamp(drag.left+dx-b.pad,b.x),b.pad+clamp(drag.top+dy-b.pad,b.y));
  });
  el.addEventListener('pointerup',e=>{
    if(drag?.id!==e.pointerId)return;
    if(drag.moved){
      ignoreClick=true;const b=bounds(),r=el.getBoundingClientRect();
      position=[Math.round(clamp(r.left-b.pad,b.x)*10000/(b.x||1)),Math.round(clamp(r.top-b.pad,b.y)*10000/(b.y||1))];onSave(...position);
    }
    drag=null;
  });
  el.addEventListener('pointercancel',()=>{drag=null;ignoreClick=true;place();});
  el.addEventListener('click',e=>{if(!ignoreClick||e.detail===0)onClick();ignoreClick=false;});
  window.addEventListener('resize',place);
  return (x,y)=>{position=[x,y];if(!drag)place();};
}

