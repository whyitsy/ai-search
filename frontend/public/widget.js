/*!
 * Test Site AI Search widget
 * Usage: <script src="https://your-domain.com/widget.js" data-target="#ai-search"></script>
 * Mounts a button in the target element; clicking opens a full-screen /search layer.
 */
(function () {
  'use strict'

  if (window.__aiSearchWidgetLoaded) return
  window.__aiSearchWidgetLoaded = true

  var script = document.currentScript
  var targetSelector = (script && script.getAttribute('data-target')) || '#ai-search'
  var label = (script && script.getAttribute('data-label')) || 'Ask AI Search'
  var baseUrl = script ? new URL(script.src, window.location.href).origin : window.location.origin
  var styleId = 'ai-search-widget-style'
  var overlay = null
  var previousOverflow = ''

  function addStyles() {
    if (document.getElementById(styleId)) return
    var style = document.createElement('style')
    style.id = styleId
    style.textContent = [
      '.aisw-button{display:inline-flex;align-items:center;gap:8px;height:44px;padding:0 18px 0 9px;border:0;border-radius:999px;background:#24a77e;color:#fff;font:600 14px/1 -apple-system,BlinkMacSystemFont,"Segoe UI",Arial,sans-serif;cursor:pointer;box-shadow:0 8px 22px rgba(19,39,40,.18);transition:background .18s ease,transform .18s ease}',
      '.aisw-button:hover{background:#146b50;transform:translateY(-1px)}',
      '.aisw-button:focus-visible{outline:3px solid rgba(36,167,126,.35);outline-offset:2px}',
      '.aisw-button svg{width:27px;height:27px;flex:none}',
      '.aisw-icon{display:grid;place-items:center;width:27px;height:27px;border-radius:50%;background:rgba(255,255,255,.18)}',
      '.aisw-overlay{position:fixed;inset:0;z-index:2147483000;display:flex;flex-direction:column;background:#fff}',
      '.aisw-bar{display:flex;align-items:center;gap:10px;height:54px;padding:0 14px 0 18px;border-bottom:1px solid #e1eae6;background:#fff;flex:none}',
      '.aisw-bar strong{font:700 14px/1 -apple-system,BlinkMacSystemFont,"Segoe UI",Arial,sans-serif;color:#132728;letter-spacing:-.01em}',
      '.aisw-bar span{font:500 11px/1 -apple-system,BlinkMacSystemFont,"Segoe UI",Arial,sans-serif;color:#787878}',
      '.aisw-close{margin-left:auto;display:grid;place-items:center;width:36px;height:36px;border:1px solid #e1eae6;border-radius:9px;background:#fff;color:#132728;cursor:pointer;font:400 22px/1 Arial,sans-serif}',
      '.aisw-close:hover{background:#eef8f4;border-color:#7fd0b7}',
      '.aisw-frame{flex:1;width:100%;border:0;background:#f7faf8}',
      '@media(max-width:640px){.aisw-bar{height:50px}.aisw-button{height:42px;font-size:13px}}'
    ].join('')
    document.head.appendChild(style)
  }

  function createButton() {
    var button = document.createElement('button')
    button.type = 'button'
    button.className = 'aisw-button'
    button.setAttribute('aria-label', label)
    button.innerHTML =
      '<span class="aisw-icon"><svg viewBox="0 0 24 24" fill="none" aria-hidden="true">' +
      '<path d="M12 3c.5 4.6 3 7.1 7.6 7.6-4.6.5-7.1 3-7.6 7.6-.5-4.6-3-7.1-7.6-7.6C9 10.1 11.5 7.6 12 3Z" fill="#fff"/>' +
      '<path d="M18.4 15.2c.2 1.8 1.2 2.8 3 3-1.8.2-2.8 1.2-3 3-.2-1.8-1.2-2.8-3-3 1.8-.2 2.8-1.2 3-3Z" fill="#fff" opacity=".65"/>' +
      '</svg></span><span class="aisw-label"></span>'
    button.querySelector('.aisw-label').textContent = label
    button.addEventListener('click', openLayer)
    return button
  }

  function closeLayer() {
    if (!overlay) return
    overlay.remove()
    overlay = null
    document.body.style.overflow = previousOverflow
    document.removeEventListener('keydown', onKeydown)
  }

  function onKeydown(event) {
    if (event.key === 'Escape') closeLayer()
  }

  function openLayer() {
    if (overlay) return
    addStyles()
    previousOverflow = document.body.style.overflow
    document.body.style.overflow = 'hidden'

    overlay = document.createElement('div')
    overlay.className = 'aisw-overlay'
    overlay.setAttribute('role', 'dialog')
    overlay.setAttribute('aria-modal', 'true')
    overlay.setAttribute('aria-label', 'AI Search')

    var bar = document.createElement('div')
    bar.className = 'aisw-bar'
    bar.innerHTML =
      '<strong>Test Site AI Search</strong><span>Full-screen search</span>' +
      '<button type="button" class="aisw-close" aria-label="Close AI Search">&times;</button>'

    var frame = document.createElement('iframe')
    frame.className = 'aisw-frame'
    frame.src = baseUrl + '/search'
    frame.title = 'AI Search'
    frame.setAttribute('allow', 'clipboard-write')

    overlay.appendChild(bar)
    overlay.appendChild(frame)
    document.body.appendChild(overlay)

    var closeButton = bar.querySelector('.aisw-close')
    if (closeButton) closeButton.addEventListener('click', closeLayer)
    document.addEventListener('keydown', onKeydown)
    closeButton && closeButton.focus()
  }

  function mount() {
    addStyles()
    var target = document.querySelector(targetSelector)
    if (!target) {
      if (window.console) {
        console.warn('[ai-search-widget] target not found:', targetSelector)
      }
      return
    }
    target.appendChild(createButton())
  }

  window.AiSearchWidget = {
    open: openLayer,
    close: closeLayer,
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', mount)
  } else {
    mount()
  }
})()
