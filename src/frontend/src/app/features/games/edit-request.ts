import { Router } from '@angular/router';

// Navigation state (not a URL parameter) keeps contextual Back working and
// means a reload of the management page never reopens the editor by itself.
export interface EditRequestState {
  editGameId: string;
}

export function editRequestState(gameId: string): EditRequestState {
  return { editGameId: gameId };
}

export function readEditRequest(router: Router): string | null {
  const state = router.currentNavigation()?.extras.state as Partial<EditRequestState> | undefined;
  return typeof state?.editGameId === 'string' && state.editGameId.length > 0 ? state.editGameId : null;
}
