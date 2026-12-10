import { Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { HttpClient } from '@angular/common/http';
import { RouterOutlet } from '@angular/router';
import { catchError, of } from 'rxjs';

interface AppInfo {
  name: string;
  version: string;
  environment: string;
}

@Component({
  imports: [RouterOutlet],
  selector: 'app-root',
  styleUrl: './app.css',
  templateUrl: './app.html',
})
export class App {
  private readonly http = inject(HttpClient);

  protected readonly info = toSignal(
    this.http.get<AppInfo>('/api/info').pipe(catchError(() => of(null))),
    { initialValue: undefined },
  );
}
