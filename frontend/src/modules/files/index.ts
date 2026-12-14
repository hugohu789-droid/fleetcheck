// What other modules may use of the files module (docs/frontend.md: modules import each other only through here).
export { addFile } from './api/files'
export { default as FilesButton } from './components/FilesButton.vue'
export { default as FilesDrawer } from './components/FilesDrawer.vue'
export { default as PhotoGallery } from './components/PhotoGallery.vue'
export { default as PhotoPicker } from './components/PhotoPicker.vue'
export { default as PhotoThumb } from './components/PhotoThumb.vue'
export { default as PhotoViewer } from './components/PhotoViewer.vue'
export { withFiles, type ChosenPhoto, type FilesOwner, type StoredFile } from './types'
