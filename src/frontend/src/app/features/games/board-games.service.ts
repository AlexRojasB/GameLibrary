import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable } from 'rxjs';

import { environment } from '../../../environments/environment';

import { BoardGame, BoardGameInput } from './board-game';
import { LibraryService } from '../library/library.service';

@Injectable({ providedIn: 'root' })
export class BoardGamesService {
  private readonly http = inject(HttpClient);
  private readonly library = inject(LibraryService);

  list(search = ''): Observable<BoardGame[]> {
    if (search.trim().length > 0) {
      // Same approach as Manage VideoGames search (GL-15): reuse Library's
      // owner-scoped server search, which carries every board game edit field.
      return this.library.browse({
        search, gameType: 'BoardGame', acquisitionStatuses: [], platformIds: [],
        genreIds: [], ratingMin: null, playerCount: null, interactionTypes: [],
        gameStatuses: [], familyFriendlyOnly: false, hidePickerExcluded: false,
      }, 'NameAsc').pipe(map((items) => items.map((item): BoardGame => ({
        id: item.id,
        name: item.name,
        coverImageUrl: item.coverImageUrl,
        coverUploadId: item.coverUploadId,
        isFamilyFriendly: item.isFamilyFriendly,
        minimumPlayers: item.minimumPlayers ?? 1,
        maximumPlayers: item.maximumPlayers ?? item.minimumPlayers ?? 1,
        approximateDuration: item.approximateDuration,
        interactionType: item.interactionType,
        acquisitionStatus: item.acquisitionStatus,
        rating: item.rating,
        notes: item.notes,
        createdAt: item.createdAt,
      }))));
    }
    return this.http.get<BoardGame[]>(`${environment.apiBaseUrl}/board-games`);
  }

  create(input: BoardGameInput): Observable<BoardGame> {
    return this.http.post<BoardGame>(`${environment.apiBaseUrl}/board-games`, this.writeInput(input, true));
  }

  update(id: string, input: BoardGameInput): Observable<BoardGame> {
    return this.http.put<BoardGame>(`${environment.apiBaseUrl}/board-games/${id}`, this.writeInput(input, false));
  }

  delete(id: string): Observable<void> {
    return this.http.delete<void>(`${environment.apiBaseUrl}/board-games/${id}`);
  }

  private writeInput(input: BoardGameInput, create: boolean): BoardGameInput {
    const { name, isFamilyFriendly, minimumPlayers, maximumPlayers, approximateDuration,
      interactionType, acquisitionStatus, rating, notes } = input;
    const coverUpdate = input.coverUpdate === undefined ? undefined : { ...input.coverUpdate };
    if (create && coverUpdate !== undefined && coverUpdate.intent !== 'keep') delete coverUpdate.expectedCover;
    return { name, isFamilyFriendly, minimumPlayers, maximumPlayers, approximateDuration,
      interactionType, acquisitionStatus, rating, notes,
      ...(coverUpdate === undefined ? {} : { coverUpdate }) };
  }
}
