import { useMutation, useQueryClient } from '@tanstack/react-query'
import { useNavigate } from 'react-router'
import { deckKeys } from '../api/decks'
import { copyDeck, groupKeys } from '../api/groups'
import { reviewKeys } from '../api/reviews'

/** Copies a shared deck and opens the copy. */
export function useCopyDeck() {
  const queryClient = useQueryClient()
  const navigate = useNavigate()

  return useMutation({
    mutationFn: copyDeck,
    onSuccess: async (deck) => {
      navigate(`/decks/${deck.id}`)
      await Promise.all([deckKeys.all, reviewKeys.all, groupKeys.all].map((queryKey) => queryClient.invalidateQueries({ queryKey })))
    },
    // The deck may have been copied in another tab or is not shared any more: show what is true now.
    onError: () => queryClient.invalidateQueries({ queryKey: groupKeys.all }),
  })
}
