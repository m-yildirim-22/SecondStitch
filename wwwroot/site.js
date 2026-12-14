document.querySelectorAll('[data-filter]').forEach(button=>button.onclick=()=>{
 document.querySelector('.active').classList.remove('active')
 button.classList.add('active')
 document.querySelectorAll('[data-kind]').forEach(card=>card.hidden=button.dataset.filter!='All'&&card.dataset.kind!=button.dataset.filter)
})
const qty=document.querySelector('[data-price]')
if(qty)qty.oninput=()=>document.querySelector('output').value=(qty.value*qty.dataset.price).toFixed(2)
document.addEventListener('submit',e=>{
 if(e.submitter)e.submitter.textContent='Working…'
})
const method=document.querySelector('select[name=method]')
if(method)method.onchange=()=>{
 document.querySelector('[name=address]').required=method.value==='Shipping'
}
