let lockCount = 0

export function lockBodyScroll(): void {
  if (lockCount === 0) document.body.classList.add('is-locked')
  lockCount += 1
}

export function unlockBodyScroll(): void {
  lockCount = Math.max(0, lockCount - 1)
  if (lockCount === 0) document.body.classList.remove('is-locked')
}
