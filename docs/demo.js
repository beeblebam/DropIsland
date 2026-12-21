const el=s=>document.querySelector(s), island=el('.island'), mini=el('.mini'), hint=el('.hint'), initial=hint.textContent;
const tr=(en,ru)=>document.documentElement.lang==='ru'?ru:en;
let leave,feedback;
function toggle(open){
 clearTimeout(leave);
 island.classList.toggle('closed',!open);
 mini.setAttribute('aria-expanded',String(open));
}
mini.onclick=()=>toggle(true);
island.onpointerenter=e=>{clearTimeout(leave);if(e.pointerType==='mouse')toggle(true)};
island.onpointerleave=e=>{if(e.pointerType==='mouse'&&!island.matches(':focus-visible, :has(:focus-visible)')) leave=setTimeout(()=>toggle(false),450)};
el('.fold').onclick=()=>toggle(false);
island.onkeydown=e=>{if(e.key==='Escape'){toggle(false);mini.focus()}};
const tabs=[...document.querySelectorAll('.tabs button')];
tabs.forEach((b,j)=>b.onclick=()=>{
 tabs.forEach(k=>k.setAttribute('aria-pressed',String(k===b)));
 el('.list').hidden=!!j;el('.photos').hidden=!j;
 clearTimeout(feedback);hint.textContent=j?tr('Drag a sample or click to download','Перетащите пример или нажмите для загрузки'):initial;
});
document.querySelectorAll('.pin').forEach(b=>b.onclick=()=>{
 const on=b.getAttribute('aria-pressed')!=='true';
 b.setAttribute('aria-pressed',String(on));
 b.setAttribute('aria-label',on?tr('Unpin','Открепить'):tr('Pin','Закрепить'));
 const list=el('.list'), pinned=r=>r.querySelector('.pin').getAttribute('aria-pressed')==='true';
 if(on)list.prepend(b.parentNode);
 [...list.children].sort((a,b)=>Number(pinned(b))-Number(pinned(a))||(pinned(a)?0:a.dataset.order-b.dataset.order)).forEach(r=>list.append(r));
 b.focus({preventScroll:true});
});
document.querySelectorAll('.copy').forEach(b=>b.onclick=async()=>{
 clearTimeout(feedback);
 try{
 const row=b.parentNode;
 if(row.dataset.order==='2'){
 const data=fetch(el('.photos img').src).then(r=>r.blob()).then(createImageBitmap.bind(window)).then(img=>{
 const c=document.createElement('canvas');c.width=img.width;c.height=img.height;c.getContext('2d').drawImage(img,0,0);
 return new Promise(resolve=>c.toBlob(resolve,'image/png'))});
 await navigator.clipboard.write([new ClipboardItem({'image/png':data})]);
 }else await navigator.clipboard.writeText(row.children[1].textContent);
 b.classList.add('ok');setTimeout(()=>b.classList.remove('ok'),1400);
 hint.textContent=tr('Sample copied','Пример скопирован');
 }catch{hint.textContent=tr('Copy unavailable in this browser','Браузер не разрешил копирование')}
 feedback=setTimeout(()=>{if(!el('.list').hidden)hint.textContent=initial},1700)
});
