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

const category = document.querySelector('select[data-clothing]')
if (category) {
 const fields = document.getElementById('clothing-details')
 const status = document.querySelector('select[name=State]')
 const label = document.getElementById('condition-label')
 const defaultLabel = label.textContent
 function updateClothingFields() {
  const clothing = category.value === category.dataset.clothing
  fields.disabled = !clothing
  fields.style.display = clothing ? 'grid' : 'none'
  label.textContent = clothing ? 'Condition and damage · what is damaged?' : defaultLabel
  fields.querySelectorAll('input,textarea').forEach(field => {
   field.required = clothing && status.value === 'Published'
  })
 }
 category.addEventListener('change', updateClothingFields)
 status.addEventListener('change', updateClothingFields)
 updateClothingFields()
}
